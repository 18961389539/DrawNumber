using System.Security.Claims;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ArchiveController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccessScopeService _scope;
    public ArchiveController(AppDbContext db, AccessScopeService scope)
    {
        _db = db;
        _scope = scope;
    }

    public record WeightsReq(double Process, double Task, double Exam, double Homework, double Attendance);

    [HttpGet("students")]
    public async Task<IActionResult> ListArchiveStudents()
    {
        var role = User.FindFirstValue(ClaimTypes.Role);
        var uid = AccessScopeService.GetUserId(User);

        var query = _db.Users.Where(u => u.Role == "student");
        if (role == "teacher")
        {
            var studentIds = await _scope.GetTeacherStudentIdsAsync(uid);
            query = query.Where(u => studentIds.Contains(u.Id));
        }
        else if (role == "student")
        {
            query = query.Where(u => u.Id == uid);
        }
        else if (role != "admin")
        {
            return Forbid();
        }

        var students = await query.OrderBy(u => u.Id).ToListAsync();
        var depts = await _db.Departments.ToDictionaryAsync(d => d.Id, d => d.Name);
        var evals = await _db.StudentEvaluations.ToDictionaryAsync(e => e.UserId);

        return Ok(students.Select(s =>
        {
            var ev = evals.GetValueOrDefault(s.Id);
            return new
            {
                s.Id,
                s.DisplayName,
                s.Email,
                departmentName = depts.GetValueOrDefault(s.DepartmentId, ""),
                totalScore = role == "teacher" ? (double?)null : ev?.TotalScore ?? 0,
                gradeLevel = role == "teacher" ? "按授课课程评估" : ev?.GradeLevel ?? "未评估"
            };
        }));
    }

    [HttpGet("student/{userId?}")]
    public async Task<IActionResult> StudentArchive(int? userId = null)
    {
        var currentUid = AccessScopeService.GetUserId(User);
        var role = User.FindFirstValue(ClaimTypes.Role);
        var isTeacher = role == "teacher";

        int targetId;
        if (role == "student")
        {
            if (userId.HasValue && userId.Value != currentUid) return Forbid();
            targetId = currentUid;
        }
        else if (role == "admin")
        {
            if (!userId.HasValue) return BadRequest(new { message = "请指定学生" });
            targetId = userId.Value;
        }
        else if (isTeacher)
        {
            if (!userId.HasValue || !await _scope.CanAccessStudentAsync(User, userId.Value)) return Forbid();
            targetId = userId.Value;
        }
        else
        {
            return Forbid();
        }

        var user = await _db.Users.FindAsync(targetId);
        if (user == null || user.Role != "student") return NotFound(new { message = "学生不存在" });

        // 教师查看档案时，评分与明细均限制在本人授课课程内；管理员与学生查看全局口径。
        var teacherCourseIds = isTeacher ? await _scope.GetTeacherCourseIdsAsync(currentUid) : null;
        var weights = await EvaluationService.GetWeightsAsync(_db);
        var storedEval = isTeacher
            ? null
            : await _db.StudentEvaluations.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == targetId);
        var eval = isTeacher
            ? await EvaluationService.EvaluateAsync(_db, targetId, weights, teacherCourseIds)
            : storedEval == null
                ? await EvaluationService.EvaluateAsync(_db, targetId, weights)
                : new EvaluationResult(
                    storedEval.ProcessScore,
                    storedEval.TaskCompletionScore,
                    storedEval.TheoryExamScore,
                    storedEval.HomeworkScore,
                    storedEval.AttendanceScore,
                    storedEval.TotalScore,
                    storedEval.GradeLevel,
                    storedEval.Suggestion);

        var dept = await _db.Departments.FindAsync(user.DepartmentId);

        var membersQuery = _db.CourseMembers.Where(m => m.UserId == targetId);
        if (teacherCourseIds != null) membersQuery = membersQuery.Where(m => teacherCourseIds.Contains(m.CourseId));
        var members = await membersQuery.ToListAsync();
        var courseIds = members.Select(m => m.CourseId).ToList();
        var courses = await _db.Courses.Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);

        var homeworksQuery = _db.Homeworks.Where(h => h.UserId == targetId);
        if (teacherCourseIds != null) homeworksQuery = homeworksQuery.Where(h => teacherCourseIds.Contains(h.CourseId));
        var homeworks = await homeworksQuery
            .OrderByDescending(h => h.SubmittedAt)
            .ToListAsync();

        var examsQuery = _db.ExamRecords.Where(r => r.UserId == targetId);
        if (teacherCourseIds != null)
        {
            var scopedExamIds = await _db.Exams
                .Where(e => teacherCourseIds.Contains(e.CourseId))
                .Select(e => e.Id)
                .ToListAsync();
            examsQuery = examsQuery.Where(r => scopedExamIds.Contains(r.ExamId));
        }
        var exams = await examsQuery.ToListAsync();
        var examDict = await _db.Exams.ToDictionaryAsync(e => e.Id, e => e.Title);

        var resources = await _db.ResourceFiles
            .Where(r => courseIds.Contains(r.CourseId) && r.FileCategory == "project_pack")
            .Take(12)
            .ToListAsync();

        var attendancesQuery = _db.Attendances.Where(a => a.UserId == targetId);
        if (teacherCourseIds != null) attendancesQuery = attendancesQuery.Where(a => teacherCourseIds.Contains(a.CourseId));
        var attendances = await attendancesQuery.ToListAsync();

        var heartbeatQuery = _db.StudyHeartbeats.Where(h => h.UserId == targetId);
        if (teacherCourseIds != null) heartbeatQuery = heartbeatQuery.Where(h => teacherCourseIds.Contains(h.CourseId));
        var studySeconds = await heartbeatQuery.SumAsync(h => (int?)h.DeltaSeconds) ?? 0;

        return Ok(new
        {
            student = new
            {
                user.Id,
                user.Username,
                user.Email,
                user.DisplayName,
                user.StudentPermission,
                departmentName = dept?.Name ?? "数字媒体学院",
                user.AvatarUrl,
                user.Bio,
                totalStudyMinutes = Math.Round(studySeconds / 60.0, 1)
            },
            evaluation = new
            {
                eval.ProcessScore,
                eval.TaskCompletionScore,
                eval.TheoryExamScore,
                eval.HomeworkScore,
                eval.AttendanceScore,
                eval.TotalScore,
                eval.GradeLevel,
                eval.Suggestion,
                weights = new
                {
                    process = weights.Process,
                    task = weights.Task,
                    exam = weights.Exam,
                    homework = weights.Homework,
                    attendance = weights.Attendance
                },
                persisted = storedEval != null,
                scope = isTeacher ? "teacher_courses" : "all_courses",
                updatedAt = storedEval?.UpdatedAt
            },
            projects = members.Where(m => courses.ContainsKey(m.CourseId)).Select(m => new
            {
                courseId = m.CourseId,
                courseTitle = courses[m.CourseId].Title,
                courseCode = courses[m.CourseId].Code,
                m.ProgressPercent,
                status = m.ProgressPercent >= 100 ? "已完成" : "实训中",
                m.UpdatedAt
            }),
            worksAndHomeworks = homeworks,
            exams = exams.Select(r => new
            {
                r.Id,
                examTitle = examDict.GetValueOrDefault(r.ExamId, "考试"),
                r.Status,
                r.TotalScore,
                r.TeacherComment,
                r.GradedAt
            }),
            resources,
            attendanceSummary = new
            {
                totalCount = attendances.Count,
                presentCount = attendances.Count(a => a.Status == "present"),
                lateCount = attendances.Count(a => a.Status == "late")
            }
        });
    }

    [Authorize(Roles = "admin")]
    [HttpPost("weights")]
    public async Task<IActionResult> UpdateWeights([FromBody] WeightsReq req)
    {
        var w = new EvaluationWeights(req.Process, req.Task, req.Exam, req.Homework, req.Attendance);
        var error = EvaluationService.ValidateWeights(w);
        if (error != null) return BadRequest(new { message = error });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await EvaluationService.SaveWeightsAsync(_db, w, uid);

        var studentIds = await _db.Users.Where(u => u.Role == "student").Select(u => u.Id).ToListAsync();
        foreach (var sid in studentIds)
        {
            await EvaluationService.RecalculateAsync(_db, sid);
        }
        return Ok(new
        {
            message = "已更新五维教学评估权重并重算全员档案",
            weights = new
            {
                process = w.Process,
                task = w.Task,
                exam = w.Exam,
                homework = w.Homework,
                attendance = w.Attendance
            }
        });
    }
}
