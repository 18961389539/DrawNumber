using System.Security.Claims;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WorksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly AccessScopeService _scope;

    public WorksController(AppDbContext db, IWebHostEnvironment env, AccessScopeService scope)
    {
        _db = db;
        _env = env;
        _scope = scope;
    }

    public record FeedbackReq(double Score, string TeacherFeedback, string Status, string? AnnotationImageDataUrl, string? AnnotationNotesJson);
    public record CreateAppointmentReq(string PreferredTime, string TopicNote);
    public record UpdateAppointmentReq(string Status, string FeedbackConclusion);

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? submissionType, [FromQuery] string? status, [FromQuery] int? courseId, [FromQuery] bool? mineOnly)
    {
        var uid = AccessScopeService.GetUserId(User);
        var query = _scope.ApplyHomeworkScope(User, _db.Homeworks.AsQueryable());

        if (mineOnly == true) query = query.Where(h => h.UserId == uid);
        if (!string.IsNullOrWhiteSpace(submissionType)) query = query.Where(h => h.SubmissionType == submissionType);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(h => h.Status == status);
        if (courseId.HasValue) query = query.Where(h => h.CourseId == courseId.Value);

        var list = await query.OrderByDescending(h => h.SubmittedAt).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);
        var visibleHomeworkIds = list.Select(h => h.Id).ToList();
        var appts = await _db.FeedbackAppointments
            .Where(a => visibleHomeworkIds.Contains(a.HomeworkId))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        return Ok(list.Select(h => new
        {
            h.Id,
            h.CourseId,
            courseName = courses.GetValueOrDefault(h.CourseId, "实训课程"),
            h.TaskId,
            h.UserId,
            studentName = users.GetValueOrDefault(h.UserId, "学员"),
            h.SubmissionType,
            h.Title,
            h.Description,
            h.FileName,
            h.FileUrl,
            h.PreviewImageUrl,
            h.AnnotationImageDataUrl,
            h.AnnotationNotesJson,
            h.Score,
            h.TeacherFeedback,
            h.Status,
            h.Version,
            h.SubmittedAt,
            h.GradedAt,
            appointments = appts.Where(a => a.HomeworkId == h.Id).Select(a => new
            {
                a.Id,
                a.PreferredTime,
                a.TopicNote,
                a.Status,
                a.FeedbackConclusion,
                a.CreatedAt,
                a.CompletedAt
            })
        }));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Submit([FromForm] int courseId, [FromForm] int taskId, [FromForm] string submissionType, [FromForm] string title, [FromForm] string? description, [FromForm] string? previewDataUrl, [FromForm] IFormFile? file)
    {
        if (string.IsNullOrWhiteSpace(title)) return BadRequest(new { message = "作品/作业标题不能为空" });
        var uid = AccessScopeService.GetUserId(User);

        var courseExists = await _db.Courses.AnyAsync(c => c.Id == courseId);
        if (!courseExists) return NotFound(new { message = "课程不存在" });
        var taskMatchesCourse = await _db.ChapterTasks.AnyAsync(t => t.Id == taskId && t.CourseId == courseId);
        if (!taskMatchesCourse) return BadRequest(new { message = "学习任务与课程不匹配" });

        var fileName = "submission_sample.png";
        var fileUrl = "";
        var previewUrl = previewDataUrl ?? "";

        if (file != null && file.Length > 0)
        {
            var dir = Path.Combine(_env.ContentRootPath, "Storage", "works");
            Directory.CreateDirectory(dir);
            fileName = Path.GetFileName(file.FileName);
            var stored = $"work_{uid}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{fileName}";
            var full = Path.Combine(dir, stored);
            await using var fs = new FileStream(full, FileMode.Create);
            await file.CopyToAsync(fs);
            fileUrl = $"/storage/works/{stored}";
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(previewUrl) && (ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".svg" or ".webp"))
                previewUrl = fileUrl;
        }

        var prevVersion = await _db.Homeworks
            .Where(h => h.UserId == uid && h.TaskId == taskId && h.SubmissionType == submissionType)
            .MaxAsync(h => (int?)h.Version) ?? 0;

        var hw = new EduHomework
        {
            CourseId = courseId,
            TaskId = taskId,
            UserId = uid,
            SubmissionType = string.IsNullOrWhiteSpace(submissionType) ? "homework" : submissionType,
            Title = title.Trim(),
            Description = description?.Trim() ?? "",
            FileName = fileName,
            FileUrl = fileUrl,
            PreviewImageUrl = previewUrl,
            Version = prevVersion + 1,
            Status = "pending"
        };
        _db.Homeworks.Add(hw);
        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, uid);

        return Ok(hw);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("{id:int}/feedback")]
    public async Task<IActionResult> GradeAndAnnotate(int id, [FromBody] FeedbackReq req)
    {
        var hw = await _db.Homeworks.FindAsync(id);
        if (hw == null) return NotFound();
        if (!await _scope.CanReviewHomeworkAsync(User, hw)) return Forbid();
        var uid = AccessScopeService.GetUserId(User);

        hw.Score = req.Score;
        hw.TeacherFeedback = req.TeacherFeedback;
        hw.Status = string.IsNullOrWhiteSpace(req.Status) ? "graded" : req.Status;
        if (!string.IsNullOrWhiteSpace(req.AnnotationImageDataUrl))
            hw.AnnotationImageDataUrl = req.AnnotationImageDataUrl;
        if (!string.IsNullOrWhiteSpace(req.AnnotationNotesJson))
            hw.AnnotationNotesJson = req.AnnotationNotesJson;
        hw.GradedAt = DateTime.UtcNow;
        hw.GradedBy = uid;

        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, hw.UserId);

        return Ok(hw);
    }

    [Authorize]
    [HttpGet("appointments")]
    public async Task<IActionResult> ListAppointments()
    {
        var uid = AccessScopeService.GetUserId(User);
        var query = _scope.ApplyAppointmentScope(User, _db.FeedbackAppointments.AsQueryable());

        var list = await query.OrderByDescending(a => a.CreatedAt).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var hws = await _db.Homeworks.ToDictionaryAsync(h => h.Id, h => h.Title);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);

        return Ok(list.Select(a => new
        {
            a.Id,
            a.HomeworkId,
            homeworkTitle = hws.GetValueOrDefault(a.HomeworkId, "实训作品"),
            a.CourseId,
            courseName = courses.GetValueOrDefault(a.CourseId, "实训课程"),
            a.StudentId,
            studentName = users.GetValueOrDefault(a.StudentId, "学员"),
            a.PreferredTime,
            a.TopicNote,
            a.Status,
            a.FeedbackConclusion,
            a.CreatedAt,
            a.CompletedAt
        }));
    }

    [Authorize]
    [HttpPost("{id:int}/appointments")]
    public async Task<IActionResult> CreateAppointment(int id, [FromBody] CreateAppointmentReq req)
    {
        var hw = await _db.Homeworks.FindAsync(id);
        if (hw == null) return NotFound();
        var uid = AccessScopeService.GetUserId(User);
        if (!User.IsInRole("admin") && hw.UserId != uid) return Forbid();

        var appt = new EduFeedbackAppointment
        {
            HomeworkId = id,
            CourseId = hw.CourseId,
            StudentId = uid,
            PreferredTime = req.PreferredTime,
            TopicNote = req.TopicNote,
            Status = "requested"
        };
        _db.FeedbackAppointments.Add(appt);
        await _db.SaveChangesAsync();
        return Ok(appt);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPut("appointments/{apptId:int}")]
    public async Task<IActionResult> UpdateAppointment(int apptId, [FromBody] UpdateAppointmentReq req)
    {
        var appt = await _db.FeedbackAppointments.FindAsync(apptId);
        if (appt == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, appt.CourseId)) return Forbid();
        var uid = AccessScopeService.GetUserId(User);
        appt.TeacherId = uid;
        appt.Status = req.Status;
        appt.FeedbackConclusion = req.FeedbackConclusion;
        if (req.Status == "completed") appt.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(appt);
    }
}
