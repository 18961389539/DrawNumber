using System.Text.Json;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Services;

public record EvaluationWeights(double Process, double Task, double Exam, double Homework, double Attendance)
{
    public double Sum => Process + Task + Exam + Homework + Attendance;
    public static EvaluationWeights Default => new(20, 20, 20, 30, 10);
}

public record EvaluationResult(
    double ProcessScore,
    double TaskCompletionScore,
    double TheoryExamScore,
    double HomeworkScore,
    double AttendanceScore,
    double TotalScore,
    string GradeLevel,
    string Suggestion);

public static class EvaluationService
{
    public static async Task EnsureWeightsAsync(AppDbContext db)
    {
        if (await db.EvaluationWeightConfigs.AnyAsync()) return;
        db.EvaluationWeightConfigs.Add(new EduEvaluationWeightConfig());
        await db.SaveChangesAsync();
    }

    public static async Task<EvaluationWeights> GetWeightsAsync(AppDbContext db)
    {
        var cfg = await db.EvaluationWeightConfigs.AsNoTracking().OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (cfg == null) return EvaluationWeights.Default;
        var weights = new EvaluationWeights(cfg.Process, cfg.Task, cfg.Exam, cfg.Homework, cfg.Attendance);
        return weights.Sum > 0 ? weights : EvaluationWeights.Default;
    }

    public static string? ValidateWeights(EvaluationWeights weights)
    {
        if (weights.Process < 0 || weights.Task < 0 || weights.Exam < 0 || weights.Homework < 0 || weights.Attendance < 0)
            return "权重不能为负数";
        if (Math.Abs(weights.Sum - 100) > 0.01)
            return "五项权重之和必须为 100%";
        return null;
    }

    public static async Task<EvaluationWeights> SaveWeightsAsync(AppDbContext db, EvaluationWeights weights, int updatedBy)
    {
        var cfg = await db.EvaluationWeightConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (cfg == null)
        {
            cfg = new EduEvaluationWeightConfig();
            db.EvaluationWeightConfigs.Add(cfg);
        }

        cfg.Process = weights.Process;
        cfg.Task = weights.Task;
        cfg.Exam = weights.Exam;
        cfg.Homework = weights.Homework;
        cfg.Attendance = weights.Attendance;
        cfg.UpdatedAt = DateTime.UtcNow;
        cfg.UpdatedBy = updatedBy;
        await db.SaveChangesAsync();
        return weights;
    }

    // 纯计算，不读取也不写入权重配置，供档案预览等只读场景使用。
    // courseIds 非空时仅统计指定课程，用于教师按授课范围查看学生档案。
    public static async Task<EvaluationResult> EvaluateAsync(
        AppDbContext db,
        int userId,
        EvaluationWeights weights,
        IReadOnlyCollection<int>? courseIds = null)
    {
        if (weights.Sum <= 0) weights = EvaluationWeights.Default;

        var heartbeatQuery = db.StudyHeartbeats.Where(h => h.UserId == userId);
        var noteQuery = db.TaskNotes.Where(n => n.UserId == userId);
        var questionQuery = db.TaskQuestions.Where(q => q.UserId == userId);
        var memberQuery = db.CourseMembers.Where(m => m.UserId == userId);
        var examQuery = db.ExamRecords.Where(r => r.UserId == userId && r.Status == "graded");
        var homeworkQuery = db.Homeworks.Where(h => h.UserId == userId && h.Score.HasValue);
        var attendanceQuery = db.Attendances.Where(a => a.UserId == userId);

        if (courseIds != null)
        {
            heartbeatQuery = heartbeatQuery.Where(h => courseIds.Contains(h.CourseId));
            noteQuery = noteQuery.Where(n => courseIds.Contains(n.CourseId));
            questionQuery = questionQuery.Where(q => courseIds.Contains(q.CourseId));
            memberQuery = memberQuery.Where(m => courseIds.Contains(m.CourseId));
            homeworkQuery = homeworkQuery.Where(h => courseIds.Contains(h.CourseId));
            attendanceQuery = attendanceQuery.Where(a => courseIds.Contains(a.CourseId));

            var scopedExamIds = db.Exams.Where(e => courseIds.Contains(e.CourseId)).Select(e => e.Id);
            examQuery = examQuery.Where(r => scopedExamIds.Contains(r.ExamId));
        }

        // 1. 学习过程分 (基于心跳累计时长与问答/笔记互动)
        var studySeconds = await heartbeatQuery.SumAsync(h => (int?)h.DeltaSeconds) ?? 0;
        var notesCount = await noteQuery.CountAsync();
        var qCount = await questionQuery.CountAsync();
        var processScore = Math.Min(100, Math.Round((studySeconds / 3600.0) * 18.0 + notesCount * 6 + qCount * 5 + 35, 1));

        // 2. 任务完成度
        var members = await memberQuery.ToListAsync();
        var taskScore = members.Count > 0
            ? Math.Round(members.Average(m => m.ProgressPercent), 1)
            : 40.0;

        // 3. 理论考试分数
        var gradedExams = await examQuery.ToListAsync();
        var examScore = gradedExams.Count > 0 ? Math.Round(gradedExams.Average(r => r.TotalScore), 1) : 70.0;

        // 4. 实训作业完成度
        var gradedHomeworks = await homeworkQuery.ToListAsync();
        var hwScore = gradedHomeworks.Count > 0 ? Math.Round(gradedHomeworks.Average(h => h.Score!.Value), 1) : 72.0;

        // 5. 学生考勤
        var attendances = await attendanceQuery.ToListAsync();
        double attendScore = 88.0;
        if (attendances.Count > 0)
        {
            var pts = attendances.Sum(a => a.Status == "present" ? 100.0 : a.Status == "late" ? 75.0 : 0.0);
            attendScore = Math.Round(pts / attendances.Count, 1);
        }

        var wTotal = weights.Sum;
        var total = Math.Round(
            (processScore * weights.Process +
             taskScore * weights.Task +
             examScore * weights.Exam +
             hwScore * weights.Homework +
             attendScore * weights.Attendance) / wTotal, 1);

        var grade = total >= 90 ? "优秀" : total >= 80 ? "良好" : total >= 70 ? "中等" : total >= 60 ? "合格" : "需重点辅导";
        var weakest = new (string Name, double Val)[]
        {
            ("学习过程与时长积累", processScore),
            ("课程任务完成度", taskScore),
            ("理论考试成绩", examScore),
            ("实训作业与作品质量", hwScore),
            ("实训考勤出勤率", attendScore)
        }.OrderBy(x => x.Val).First();

        var suggestion = $"综合评价为【{grade}】（{total} 分）。建议重点加强「{weakest.Name}」（当前 {weakest.Val} 分），" +
                         $"结合游戏美术/影视动画预约反馈机制与配套 36 套工程文件多做临摹与实操巩固。";

        return new EvaluationResult(processScore, taskScore, examScore, hwScore, attendScore, total, grade, suggestion);
    }

    public static async Task<EduStudentEvaluation> RecalculateAsync(AppDbContext db, int userId)
    {
        var weights = await GetWeightsAsync(db);
        var result = await EvaluateAsync(db, userId, weights);

        var eval = await db.StudentEvaluations.FirstOrDefaultAsync(e => e.UserId == userId);
        if (eval == null)
        {
            eval = new EduStudentEvaluation { UserId = userId };
            db.StudentEvaluations.Add(eval);
        }

        eval.ProcessScore = result.ProcessScore;
        eval.TaskCompletionScore = result.TaskCompletionScore;
        eval.TheoryExamScore = result.TheoryExamScore;
        eval.HomeworkScore = result.HomeworkScore;
        eval.AttendanceScore = result.AttendanceScore;
        eval.TotalScore = result.TotalScore;
        eval.GradeLevel = result.GradeLevel;
        eval.Suggestion = result.Suggestion;
        eval.WeightsJson = JsonSerializer.Serialize(new
        {
            process = weights.Process,
            task = weights.Task,
            exam = weights.Exam,
            homework = weights.Homework,
            attendance = weights.Attendance
        });
        eval.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return eval;
    }
}
