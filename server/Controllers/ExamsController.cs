using System.Security.Claims;
using System.Text.Json;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExamsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ExamsController(AppDbContext db) => _db = db;

    public record QuestionReq(int CourseId, int? ChapterTaskId, string QuestionType, string Stem, List<string> Options, string CorrectAnswer, string Analysis, string Difficulty);
    public record CreateExamReq(int CourseId, string Title, string ExamCategory, int DurationMinutes, int TotalScore, List<int> QuestionIds);
    public record SubmitExamReq(Dictionary<string, string> Answers);
    public record GradeExamReq(double SubjectiveScore, double? OverrideTotalScore, string TeacherComment);

    [Authorize]
    [HttpGet("questions")]
    public async Task<IActionResult> SearchQuestions([FromQuery] string? questionType, [FromQuery] int? courseId, [FromQuery] string? keyword)
    {
        var query = _db.Questions.AsQueryable();
        if (!string.IsNullOrWhiteSpace(questionType)) query = query.Where(q => q.QuestionType == questionType);
        if (courseId.HasValue) query = query.Where(q => q.CourseId == courseId.Value);
        if (!string.IsNullOrWhiteSpace(keyword)) query = query.Where(q => q.Stem.Contains(keyword) || q.Analysis.Contains(keyword));

        var list = await query.OrderByDescending(q => q.Id).ToListAsync();
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);

        return Ok(list.Select(q => new
        {
            q.Id,
            q.CourseId,
            courseName = courses.GetValueOrDefault(q.CourseId, "公共题库"),
            q.ChapterTaskId,
            q.QuestionType,
            q.Stem,
            options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
            q.CorrectAnswer,
            q.Analysis,
            q.Difficulty,
            q.CreatedAt
        }));
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("questions")]
    public async Task<IActionResult> CreateQuestion([FromBody] QuestionReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Stem)) return BadRequest(new { message = "题干不能为空" });
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var q = new EduQuestion
        {
            CourseId = req.CourseId,
            ChapterTaskId = req.ChapterTaskId,
            QuestionType = req.QuestionType,
            Stem = req.Stem.Trim(),
            OptionsJson = JsonSerializer.Serialize(req.Options ?? []),
            CorrectAnswer = req.CorrectAnswer?.Trim() ?? "",
            Analysis = req.Analysis?.Trim() ?? "",
            Difficulty = string.IsNullOrWhiteSpace(req.Difficulty) ? "中等" : req.Difficulty,
            CreatedBy = uid
        };
        _db.Questions.Add(q);
        await _db.SaveChangesAsync();
        return Ok(q);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPut("questions/{id:int}")]
    public async Task<IActionResult> UpdateQuestion(int id, [FromBody] QuestionReq req)
    {
        var q = await _db.Questions.FindAsync(id);
        if (q == null) return NotFound();
        q.CourseId = req.CourseId;
        q.ChapterTaskId = req.ChapterTaskId;
        q.QuestionType = req.QuestionType;
        q.Stem = req.Stem.Trim();
        q.OptionsJson = JsonSerializer.Serialize(req.Options ?? []);
        q.CorrectAnswer = req.CorrectAnswer?.Trim() ?? "";
        q.Analysis = req.Analysis?.Trim() ?? "";
        q.Difficulty = req.Difficulty;
        await _db.SaveChangesAsync();
        return Ok(q);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpDelete("questions/{id:int}")]
    public async Task<IActionResult> DeleteQuestion(int id)
    {
        var q = await _db.Questions.FindAsync(id);
        if (q == null) return NotFound();
        _db.Questions.Remove(q);
        await _db.SaveChangesAsync();
        return Ok(new { deleted = true });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> ListExams()
    {
        var exams = await _db.Exams.OrderByDescending(e => e.Id).ToListAsync();
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);
        return Ok(exams.Select(e => new
        {
            e.Id,
            e.CourseId,
            courseName = courses.GetValueOrDefault(e.CourseId, ""),
            e.Title,
            e.ExamCategory,
            e.DurationMinutes,
            e.TotalScore,
            questionIds = JsonSerializer.Deserialize<List<int>>(e.QuestionIdsJson) ?? [],
            e.OpenStartAt,
            e.OpenEndAt,
            e.IsPublished
        }));
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost]
    public async Task<IActionResult> CreateExam([FromBody] CreateExamReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || req.QuestionIds.Count == 0)
            return BadRequest(new { message = "考试名称和题目不能为空" });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = new EduExam
        {
            CourseId = req.CourseId,
            Title = req.Title.Trim(),
            ExamCategory = string.IsNullOrWhiteSpace(req.ExamCategory) ? "专项考试" : req.ExamCategory,
            DurationMinutes = req.DurationMinutes > 0 ? req.DurationMinutes : 45,
            TotalScore = req.TotalScore > 0 ? req.TotalScore : 100,
            QuestionIdsJson = JsonSerializer.Serialize(req.QuestionIds),
            CreatedBy = uid
        };
        _db.Exams.Add(exam);
        await _db.SaveChangesAsync();
        return Ok(exam);
    }

    [Authorize]
    [HttpGet("my")]
    public async Task<IActionResult> MyExams()
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exams = await _db.Exams.Where(e => e.IsPublished).OrderByDescending(e => e.Id).ToListAsync();
        var records = await _db.ExamRecords.Where(r => r.UserId == uid).ToDictionaryAsync(r => r.ExamId);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);

        return Ok(exams.Select(e =>
        {
            var rec = records.GetValueOrDefault(e.Id);
            return new
            {
                examId = e.Id,
                e.Title,
                e.CourseId,
                courseName = courses.GetValueOrDefault(e.CourseId, ""),
                e.ExamCategory,
                e.DurationMinutes,
                maxScore = e.TotalScore,
                recordId = rec?.Id,
                status = rec?.Status ?? "unsubmitted", // unsubmitted(未交卷), ungraded(未批阅), graded(已批阅)
                objectiveScore = rec?.ObjectiveScore ?? 0,
                subjectiveScore = rec?.SubjectiveScore ?? 0,
                totalScore = rec?.TotalScore ?? 0,
                teacherComment = rec?.TeacherComment ?? "",
                submittedAt = rec?.SubmittedAt,
                gradedAt = rec?.GradedAt
            };
        }));
    }

    [Authorize]
    [HttpGet("{examId:int}/paper")]
    public async Task<IActionResult> GetPaper(int examId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = await _db.Exams.FindAsync(examId);
        if (exam == null) return NotFound();
        var qIds = JsonSerializer.Deserialize<List<int>>(exam.QuestionIdsJson) ?? [];
        var qs = await _db.Questions.Where(q => qIds.Contains(q.Id)).ToListAsync();
        var rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);

        return Ok(new
        {
            exam,
            questions = qs.Select(q => new
            {
                q.Id,
                q.QuestionType,
                q.Stem,
                options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
                correctAnswer = rec?.Status == "graded" ? q.CorrectAnswer : null,
                analysis = rec?.Status == "graded" ? q.Analysis : null
            }),
            record = rec == null ? null : new
            {
                rec.Id,
                rec.Status,
                answers = JsonSerializer.Deserialize<Dictionary<string, string>>(rec.AnswersJson) ?? [],
                rec.ObjectiveScore,
                rec.SubjectiveScore,
                rec.TotalScore,
                rec.TeacherComment
            }
        });
    }

    [Authorize]
    [HttpPost("{examId:int}/submit")]
    public async Task<IActionResult> SubmitExam(int examId, [FromBody] SubmitExamReq req)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = await _db.Exams.FindAsync(examId);
        if (exam == null) return NotFound();

        var qIds = JsonSerializer.Deserialize<List<int>>(exam.QuestionIdsJson) ?? [];
        var qs = await _db.Questions.Where(q => qIds.Contains(q.Id)).ToListAsync();
        var perQ = qs.Count > 0 ? Math.Round((double)exam.TotalScore / qs.Count, 1) : 0;

        double objScore = 0;
        var hasSubjective = false;
        foreach (var q in qs)
        {
            var ans = req.Answers.GetValueOrDefault(q.Id.ToString(), "").Trim();
            if (q.QuestionType == "essay")
            {
                hasSubjective = true;
            }
            else if (string.Equals(ans, q.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                objScore += perQ;
            }
        }

        var rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);
        if (rec == null)
        {
            rec = new EduExamRecord { ExamId = examId, UserId = uid };
            _db.ExamRecords.Add(rec);
        }

        rec.AnswersJson = JsonSerializer.Serialize(req.Answers ?? new Dictionary<string, string>());
        rec.ObjectiveScore = Math.Round(objScore, 1);
        rec.SubjectiveScore = 0;
        rec.TotalScore = Math.Round(objScore, 1);
        rec.SubmittedAt = DateTime.UtcNow;
        rec.Status = hasSubjective ? "ungraded" : "graded";
        if (!hasSubjective)
        {
            rec.GradedAt = DateTime.UtcNow;
            rec.TeacherComment = "系统自动判分完成";
        }

        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, uid);
        return Ok(rec);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpGet("records/all")]
    public async Task<IActionResult> AllRecords([FromQuery] string? status)
    {
        var query = _db.ExamRecords.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status);
        var list = await query.OrderByDescending(r => r.SubmittedAt ?? DateTime.MinValue).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var exams = await _db.Exams.ToDictionaryAsync(e => e.Id);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);

        return Ok(list.Select(r =>
        {
            var exam = exams.GetValueOrDefault(r.ExamId);
            return new
            {
                r.Id,
                r.ExamId,
                examTitle = exam?.Title ?? "实训考试",
                courseName = exam != null ? courses.GetValueOrDefault(exam.CourseId, "") : "",
                r.UserId,
                studentName = users.GetValueOrDefault(r.UserId, "学员"),
                r.Status,
                answers = JsonSerializer.Deserialize<Dictionary<string, string>>(r.AnswersJson) ?? [],
                r.ObjectiveScore,
                r.SubjectiveScore,
                r.TotalScore,
                r.TeacherComment,
                r.SubmittedAt,
                r.GradedAt
            };
        }));
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("records/{recordId:int}/grade")]
    public async Task<IActionResult> GradeRecord(int recordId, [FromBody] GradeExamReq req)
    {
        var rec = await _db.ExamRecords.FindAsync(recordId);
        if (rec == null) return NotFound();
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        rec.SubjectiveScore = req.SubjectiveScore;
        rec.TotalScore = req.OverrideTotalScore ?? Math.Min(100, Math.Round(rec.ObjectiveScore + req.SubjectiveScore, 1));
        rec.TeacherComment = req.TeacherComment ?? "";
        rec.Status = "graded";
        rec.GradedAt = DateTime.UtcNow;
        rec.GradedBy = uid;

        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, rec.UserId);
        return Ok(rec);
    }
}
