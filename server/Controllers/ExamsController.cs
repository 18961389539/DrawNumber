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
    private readonly AccessScopeService _scope;
    public ExamsController(AppDbContext db, AccessScopeService scope)
    {
        _db = db;
        _scope = scope;
    }

    // 交卷截止后的网络宽限时间；宽限内交卷会被标记为迟到交卷。
    private const int SubmitGraceSeconds = 60;

    public record QuestionReq(int CourseId, int? ChapterTaskId, string QuestionType, string Stem, List<string> Options, string CorrectAnswer, string Analysis, string Difficulty);
    public record CreateExamReq(int CourseId, string Title, string ExamCategory, int DurationMinutes, int TotalScore, List<int> QuestionIds);
    public record SubmitExamReq(Dictionary<string, string> Answers);
    public record GradeExamReq(double SubjectiveScore, double? OverrideTotalScore, string TeacherComment);
    public record ResetExamReq(DateTime? RetakeOpenUntil);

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
        var now = DateTime.UtcNow;
        var exams = await _db.Exams.Where(e => e.IsPublished).OrderByDescending(e => e.Id).ToListAsync();
        var records = await _db.ExamRecords.Where(r => r.UserId == uid).ToDictionaryAsync(r => r.ExamId);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);

        return Ok(exams.Select(e =>
        {
            var rec = records.GetValueOrDefault(e.Id);
            var started = rec?.StartedAt ?? rec?.SubmittedAt;
            return new
            {
                examId = e.Id,
                e.Title,
                e.CourseId,
                courseName = courses.GetValueOrDefault(e.CourseId, ""),
                e.ExamCategory,
                e.DurationMinutes,
                maxScore = e.TotalScore,
                openStartAt = e.OpenStartAt,
                openEndAt = EffectiveOpenEnd(e, rec),
                recordId = rec?.Id,
                status = rec?.Status ?? "unsubmitted", // unsubmitted(未交卷), ungraded(未批阅), graded(已批阅)
                objectiveScore = rec?.ObjectiveScore ?? 0,
                subjectiveScore = rec?.SubjectiveScore ?? 0,
                totalScore = rec?.TotalScore ?? 0,
                teacherComment = rec?.TeacherComment ?? "",
                startedAt = started,
                deadlineAt = rec?.DeadlineAt,
                remainingSeconds = rec?.Status == "unsubmitted" && rec.StartedAt != null
                    ? RemainingSeconds(rec, now)
                    : (int?)null,
                submittedLate = rec?.SubmittedLate ?? false,
                retakeOpenUntil = rec?.RetakeOpenUntil,
                canStart = now >= e.OpenStartAt && now <= EffectiveOpenEnd(e, rec),
                submittedAt = rec?.SubmittedAt,
                gradedAt = rec?.GradedAt
            };
        }));
    }

    [Authorize]
    [HttpPost("{examId:int}/start")]
    public async Task<IActionResult> StartExam(int examId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = await _db.Exams.FindAsync(examId);
        if (exam == null || !exam.IsPublished) return NotFound(new { message = "考试不存在或尚未发布" });

        var now = DateTime.UtcNow;
        var rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);

        if (now < exam.OpenStartAt)
            return BadRequest(new { message = "考试尚未开始", openStartAt = exam.OpenStartAt });
        if (now > EffectiveOpenEnd(exam, rec))
            return BadRequest(new { message = "考试已结束，不能再开始答题", openEndAt = EffectiveOpenEnd(exam, rec) });

        if (rec == null)
        {
            rec = new EduExamRecord
            {
                ExamId = examId,
                UserId = uid,
                Status = "unsubmitted",
                StartedAt = now,
                DeadlineAt = CalculateDeadline(now, exam, exam.OpenEndAt)
            };
            _db.ExamRecords.Add(rec);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // 并发开考由唯一索引兜底，重新读取已创建的记录。
                _db.Entry(rec).State = EntityState.Detached;
                rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);
                if (rec == null) return Conflict(new { message = "开考状态创建失败，请重试" });
            }
        }
        else
        {
            if (rec.Status != "unsubmitted")
                return Conflict(new { message = "该考试已交卷，不能重复作答", status = rec.Status });

            if (rec.StartedAt == null)
            {
                rec.StartedAt = now;
                rec.DeadlineAt = CalculateDeadline(now, exam, EffectiveOpenEnd(exam, rec));
                await _db.SaveChangesAsync();
            }
        }

        return Ok(new
        {
            startedAt = rec.StartedAt,
            deadlineAt = rec.DeadlineAt,
            remainingSeconds = RemainingSeconds(rec, now),
            serverNow = now,
            graceSeconds = SubmitGraceSeconds
        });
    }

    [Authorize]
    [HttpGet("{examId:int}/paper")]
    public async Task<IActionResult> GetPaper(int examId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = await _db.Exams.FindAsync(examId);
        if (exam == null || !exam.IsPublished) return NotFound(new { message = "考试不存在或尚未发布" });

        var now = DateTime.UtcNow;
        var rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);

        if (rec == null || (rec.StartedAt == null && rec.SubmittedAt == null))
        {
            var effectiveOpenEnd = rec == null ? exam.OpenEndAt : EffectiveOpenEnd(exam, rec);
            var canStart = now >= exam.OpenStartAt && now <= effectiveOpenEnd;
            return Ok(new
            {
                exam,
                questions = Array.Empty<object>(),
                record = (object?)null,
                notStarted = true,
                canStart,
                message = canStart
                    ? "点击开始答题后由服务端计时，刷新或更换设备都不会重置剩余时间"
                    : now < exam.OpenStartAt ? "考试尚未开始" : "考试已结束",
                openStartAt = exam.OpenStartAt,
                openEndAt = effectiveOpenEnd,
                serverNow = now,
                remainingSeconds = exam.DurationMinutes * 60
            });
        }

        var qIds = JsonSerializer.Deserialize<List<int>>(exam.QuestionIdsJson) ?? [];
        var qs = OrderQuestions(await _db.Questions.Where(q => qIds.Contains(q.Id)).ToListAsync(), qIds);
        var deadline = rec.DeadlineAt ?? CalculateDeadline(rec.StartedAt ?? rec.SubmittedAt!.Value, exam, EffectiveOpenEnd(exam, rec));
        var expired = rec.Status == "unsubmitted" && now > deadline.AddSeconds(SubmitGraceSeconds);

        return Ok(new
        {
            exam,
            questions = qs.Select(q => new
            {
                q.Id,
                q.QuestionType,
                q.Stem,
                options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
                correctAnswer = rec.Status == "graded" ? q.CorrectAnswer : null,
                analysis = rec.Status == "graded" ? q.Analysis : null
            }),
            record = new
            {
                rec.Id,
                rec.Status,
                answers = JsonSerializer.Deserialize<Dictionary<string, string>>(rec.AnswersJson) ?? [],
                rec.ObjectiveScore,
                rec.SubjectiveScore,
                rec.TotalScore,
                rec.TeacherComment,
                rec.StartedAt,
                rec.DeadlineAt,
                rec.SubmittedAt,
                rec.SubmittedLate
            },
            notStarted = false,
            expired,
            deadlineAt = deadline,
            remainingSeconds = rec.Status == "unsubmitted" ? RemainingSeconds(rec, now) : 0,
            serverNow = now,
            graceSeconds = SubmitGraceSeconds
        });
    }

    [Authorize]
    [HttpPost("{examId:int}/submit")]
    public async Task<IActionResult> SubmitExam(int examId, [FromBody] SubmitExamReq req)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exam = await _db.Exams.FindAsync(examId);
        if (exam == null) return NotFound();

        var rec = await _db.ExamRecords.FirstOrDefaultAsync(r => r.ExamId == examId && r.UserId == uid);
        if (rec == null || rec.StartedAt == null)
            return BadRequest(new { message = "尚未开始答题，无法交卷" });
        if (rec.Status != "unsubmitted")
            return Conflict(new { message = "答卷已提交，不可重复交卷", status = rec.Status });

        var now = DateTime.UtcNow;
        var deadline = rec.DeadlineAt ?? CalculateDeadline(rec.StartedAt.Value, exam, EffectiveOpenEnd(exam, rec));
        if (now > deadline.AddSeconds(SubmitGraceSeconds))
            return Conflict(new { message = "考试已截止，无法交卷", deadlineAt = deadline });

        var answers = req.Answers ?? new Dictionary<string, string>();
        var qIds = JsonSerializer.Deserialize<List<int>>(exam.QuestionIdsJson) ?? [];
        var qs = await _db.Questions.Where(q => qIds.Contains(q.Id)).ToListAsync();
        var perQ = qs.Count > 0 ? Math.Round((double)exam.TotalScore / qs.Count, 1) : 0;

        double objScore = 0;
        var hasSubjective = false;
        foreach (var q in qs)
        {
            var ans = answers.GetValueOrDefault(q.Id.ToString(), "").Trim();
            if (q.QuestionType == "essay")
            {
                hasSubjective = true;
            }
            else if (string.Equals(ans, q.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                objScore += perQ;
            }
        }

        var submittedLate = now > deadline;
        var status = hasSubjective ? "ungraded" : "graded";
        var gradedAt = hasSubjective ? (DateTime?)null : now;
        var comment = hasSubjective ? "" : "系统自动判分完成";
        var answersJson = JsonSerializer.Serialize(answers);

        // 条件更新同时校验重置代数：教师在读取与写入之间重置记录时，旧答卷不会写回。
        var expectedResetCount = rec.ResetCount;
        var affected = await _db.ExamRecords
            .Where(r => r.Id == rec.Id && r.Status == "unsubmitted" && r.ResetCount == expectedResetCount)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.AnswersJson, answersJson)
                .SetProperty(r => r.ObjectiveScore, Math.Round(objScore, 1))
                .SetProperty(r => r.SubjectiveScore, 0)
                .SetProperty(r => r.TotalScore, Math.Round(objScore, 1))
                .SetProperty(r => r.SubmittedAt, now)
                .SetProperty(r => r.SubmittedLate, submittedLate)
                .SetProperty(r => r.Status, status)
                .SetProperty(r => r.GradedAt, gradedAt)
                .SetProperty(r => r.TeacherComment, comment));

        if (affected == 0)
            return Conflict(new { message = "答卷已提交，不可重复交卷" });

        _db.Entry(rec).State = EntityState.Detached;
        await EvaluationService.RecalculateAsync(_db, uid);
        var updated = await _db.ExamRecords.FindAsync(rec.Id);
        return Ok(updated);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpGet("records/all")]
    public async Task<IActionResult> AllRecords([FromQuery] string? status)
    {
        var query = _db.ExamRecords.AsQueryable();
        if (!User.IsInRole("admin"))
        {
            var teacherId = AccessScopeService.GetUserId(User);
            var courseIds = _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id);
            var examIds = _db.Exams.Where(e => courseIds.Contains(e.CourseId)).Select(e => e.Id);
            query = query.Where(r => examIds.Contains(r.ExamId));
        }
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
                r.StartedAt,
                r.DeadlineAt,
                r.RetakeOpenUntil,
                r.SubmittedAt,
                r.SubmittedLate,
                r.GradedAt,
                r.ResetCount,
                examOpenEndAt = exam?.OpenEndAt
            };
        }));
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("records/{recordId:int}/grade")]
    public async Task<IActionResult> GradeRecord(int recordId, [FromBody] GradeExamReq req)
    {
        var rec = await _db.ExamRecords.FindAsync(recordId);
        if (rec == null) return NotFound();
        if (rec.Status == "unsubmitted")
            return Conflict(new { message = "该学员尚未交卷，不能批阅" });
        var exam = await _db.Exams.FindAsync(rec.ExamId);
        if (exam == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, exam.CourseId)) return Forbid();
        var uid = AccessScopeService.GetUserId(User);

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

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("records/{recordId:int}/reset")]
    public async Task<IActionResult> ResetRecord(int recordId, [FromBody] ResetExamReq req)
    {
        var rec = await _db.ExamRecords.FindAsync(recordId);
        if (rec == null) return NotFound();
        var exam = await _db.Exams.FindAsync(rec.ExamId);
        if (exam == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, exam.CourseId)) return Forbid();

        var now = DateTime.UtcNow;
        if (req.RetakeOpenUntil.HasValue && req.RetakeOpenUntil.Value <= now)
            return BadRequest(new { message = "补考截止时间必须晚于当前时间" });

        // 原考试窗口已结束时，必须显式设置补考窗口，否则学生重置后仍无法开考。
        if (now > exam.OpenEndAt && req.RetakeOpenUntil == null)
            return Conflict(new { message = "原考试窗口已结束，请先设置补考截止时间后再重置" });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        rec.RetakeOpenUntil = req.RetakeOpenUntil;
        rec.Status = "unsubmitted";
        rec.AnswersJson = "{}";
        rec.ObjectiveScore = 0;
        rec.SubjectiveScore = 0;
        rec.TotalScore = 0;
        rec.TeacherComment = "";
        rec.StartedAt = null;
        rec.DeadlineAt = null;
        rec.SubmittedAt = null;
        rec.SubmittedLate = false;
        rec.GradedAt = null;
        rec.GradedBy = null;
        rec.ResetCount += 1;
        rec.LastResetAt = DateTime.UtcNow;
        rec.ResetBy = uid;

        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, rec.UserId);
        return Ok(new
        {
            message = "已重置该学员的考试记录，可重新开始答题",
            rec.Id,
            rec.ResetCount,
            rec.RetakeOpenUntil
        });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpGet("records/{recordId:int}")]
    public async Task<IActionResult> RecordDetail(int recordId)
    {
        var rec = await _db.ExamRecords.FindAsync(recordId);
        if (rec == null) return NotFound();
        var exam = await _db.Exams.FindAsync(rec.ExamId);
        if (exam == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, exam.CourseId)) return Forbid();

        var qIds = JsonSerializer.Deserialize<List<int>>(exam.QuestionIdsJson) ?? [];
        var qs = OrderQuestions(await _db.Questions.Where(q => qIds.Contains(q.Id)).ToListAsync(), qIds);
        var answers = JsonSerializer.Deserialize<Dictionary<string, string>>(rec.AnswersJson) ?? [];
        var student = await _db.Users.FindAsync(rec.UserId);

        return Ok(new
        {
            record = new
            {
                rec.Id,
                rec.ExamId,
                rec.UserId,
                rec.Status,
                answers,
                rec.ObjectiveScore,
                rec.SubjectiveScore,
                rec.TotalScore,
                rec.TeacherComment,
                rec.SubmittedAt,
                rec.GradedAt
            },
            exam = new { exam.Id, exam.Title, exam.DurationMinutes, exam.TotalScore, exam.CourseId },
            studentName = student?.DisplayName ?? "学员",
            questions = qs.Select(q =>
            {
                var studentAnswer = answers.GetValueOrDefault(q.Id.ToString(), "");
                var isObjective = q.QuestionType != "essay";
                var isCorrect = isObjective && string.Equals((studentAnswer ?? "").Trim(), (q.CorrectAnswer ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                return new
                {
                    q.Id,
                    q.QuestionType,
                    q.Stem,
                    options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
                    q.CorrectAnswer,
                    q.Analysis,
                    studentAnswer,
                    isObjective,
                    isCorrect = isObjective ? isCorrect : (bool?)null
                };
            })
        });
    }

    private static List<EduQuestion> OrderQuestions(List<EduQuestion> qs, List<int> qIds)
    {
        var map = qs.ToDictionary(q => q.Id);
        return qIds.Where(map.ContainsKey).Select(id => map[id]).ToList();
    }

    private static DateTime EffectiveOpenEnd(EduExam exam, EduExamRecord? rec)
    {
        if (rec?.RetakeOpenUntil != null && rec.RetakeOpenUntil > exam.OpenEndAt)
            return rec.RetakeOpenUntil.Value;
        return exam.OpenEndAt;
    }

    private static DateTime CalculateDeadline(DateTime start, EduExam exam, DateTime openEnd)
    {
        var byDuration = start.AddMinutes(exam.DurationMinutes);
        return byDuration < openEnd ? byDuration : openEnd;
    }

    private static int RemainingSeconds(EduExamRecord rec, DateTime now)
    {
        if (rec.DeadlineAt == null) return 0;
        return Math.Max(0, (int)Math.Ceiling((rec.DeadlineAt.Value - now).TotalSeconds));
    }
}
