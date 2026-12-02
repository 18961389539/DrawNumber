using System.Security.Claims;
using System.Text.Json;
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
    public ArchiveController(AppDbContext db) => _db = db;

    public record WeightsReq(double Process, double Task, double Exam, double Homework, double Attendance);

    [HttpGet("students")]
    public async Task<IActionResult> ListArchiveStudents()
    {
        var students = await _db.Users.Where(u => u.Role == "student").OrderBy(u => u.Id).ToListAsync();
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
                totalScore = ev?.TotalScore ?? 0,
                gradeLevel = ev?.GradeLevel ?? "未评估"
            };
        }));
    }

    [HttpGet("student/{userId?}")]
    public async Task<IActionResult> StudentArchive(int? userId = null)
    {
        var currentUid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = User.FindFirstValue(ClaimTypes.Role);
        var targetId = (userId.HasValue && role != "student") ? userId.Value : currentUid;

        var user = await _db.Users.FindAsync(targetId);
        if (user == null) return NotFound();

        var eval = await EvaluationService.RecalculateAsync(_db, targetId);
        var dept = await _db.Departments.FindAsync(user.DepartmentId);

        var members = await _db.CourseMembers.Where(m => m.UserId == targetId).ToListAsync();
        var courseIds = members.Select(m => m.CourseId).ToList();
        var courses = await _db.Courses.Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);

        var homeworks = await _db.Homeworks
            .Where(h => h.UserId == targetId)
            .OrderByDescending(h => h.SubmittedAt)
            .ToListAsync();

        var exams = await _db.ExamRecords
            .Where(r => r.UserId == targetId)
            .ToListAsync();
        var examDict = await _db.Exams.ToDictionaryAsync(e => e.Id, e => e.Title);

        var resources = await _db.ResourceFiles
            .Where(r => courseIds.Contains(r.CourseId) && r.FileCategory == "project_pack")
            .Take(12)
            .ToListAsync();

        var attendances = await _db.Attendances.Where(a => a.UserId == targetId).ToListAsync();
        var studySeconds = await _db.StudyHeartbeats.Where(h => h.UserId == targetId).SumAsync(h => (int?)h.DeltaSeconds) ?? 0;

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
                weights = JsonSerializer.Deserialize<Dictionary<string, double>>(eval.WeightsJson),
                eval.UpdatedAt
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

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("weights")]
    public async Task<IActionResult> UpdateWeights([FromBody] WeightsReq req)
    {
        var w = new EvaluationWeights(req.Process, req.Task, req.Exam, req.Homework, req.Attendance);
        var studentIds = await _db.Users.Where(u => u.Role == "student").Select(u => u.Id).ToListAsync();
        foreach (var sid in studentIds)
        {
            await EvaluationService.RecalculateAsync(_db, sid, w);
        }
        return Ok(new { message = "已更新五维教学评估权重并重算全员档案" });
    }
}
