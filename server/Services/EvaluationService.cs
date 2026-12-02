using System.Text.Json;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Services;

public record EvaluationWeights(double Process, double Task, double Exam, double Homework, double Attendance);

public static class EvaluationService
{
    public static async Task<EduStudentEvaluation> RecalculateAsync(AppDbContext db, int userId, EvaluationWeights? customWeights = null)
    {
        var weights = customWeights ?? new EvaluationWeights(20, 20, 20, 30, 10);
        var weightSum = weights.Process + weights.Task + weights.Exam + weights.Homework + weights.Attendance;
        if (weightSum <= 0) weights = new EvaluationWeights(20, 20, 20, 30, 10);

        // 1. 学习过程分 (基于心跳累计时长与问答/笔记互动)
        var studySeconds = await db.StudyHeartbeats.Where(h => h.UserId == userId).SumAsync(h => (int?)h.DeltaSeconds) ?? 0;
        var notesCount = await db.TaskNotes.CountAsync(n => n.UserId == userId);
        var qCount = await db.TaskQuestions.CountAsync(q => q.UserId == userId);
        var processScore = Math.Min(100, Math.Round((studySeconds / 3600.0) * 18.0 + notesCount * 6 + qCount * 5 + 35, 1));

        // 2. 任务完成度
        var members = await db.CourseMembers.Where(m => m.UserId == userId).ToListAsync();
        var taskScore = members.Count > 0
            ? Math.Round(members.Average(m => m.ProgressPercent), 1)
            : 40.0;

        // 3. 理论考试分数
        var gradedExams = await db.ExamRecords.Where(r => r.UserId == userId && r.Status == "graded").ToListAsync();
        var examScore = gradedExams.Count > 0 ? Math.Round(gradedExams.Average(r => r.TotalScore), 1) : 70.0;

        // 4. 实训作业完成度
        var gradedHomeworks = await db.Homeworks.Where(h => h.UserId == userId && h.Score.HasValue).ToListAsync();
        var hwScore = gradedHomeworks.Count > 0 ? Math.Round(gradedHomeworks.Average(h => h.Score!.Value), 1) : 72.0;

        // 5. 学生考勤
        var attendances = await db.Attendances.Where(a => a.UserId == userId).ToListAsync();
        double attendScore = 88.0;
        if (attendances.Count > 0)
        {
            var pts = attendances.Sum(a => a.Status == "present" ? 100.0 : a.Status == "late" ? 75.0 : 0.0);
            attendScore = Math.Round(pts / attendances.Count, 1);
        }

        var wTotal = weights.Process + weights.Task + weights.Exam + weights.Homework + weights.Attendance;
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

        var eval = await db.StudentEvaluations.FirstOrDefaultAsync(e => e.UserId == userId);
        if (eval == null)
        {
            eval = new EduStudentEvaluation { UserId = userId };
            db.StudentEvaluations.Add(eval);
        }

        eval.ProcessScore = processScore;
        eval.TaskCompletionScore = taskScore;
        eval.TheoryExamScore = examScore;
        eval.HomeworkScore = hwScore;
        eval.AttendanceScore = attendScore;
        eval.TotalScore = total;
        eval.GradeLevel = grade;
        eval.Suggestion = suggestion;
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
