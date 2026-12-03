using System.Security.Claims;
using System.Text;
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
public class LearningController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly AccessScopeService _scope;

    public LearningController(AppDbContext db, IWebHostEnvironment env, AccessScopeService scope)
    {
        _db = db;
        _env = env;
        _scope = scope;
    }

    public record HeartbeatReq(int CourseId, int TaskId, int DeltaSeconds, int LastPositionSeconds, bool MarkCompleted, string? DeviceType);
    public record NoteReq(int CourseId, int TaskId, string Content, bool IsSharedToClassmates);
    public record ReplyQuestionReq(string ReplyContent);
    public record CreateTopicReq(string Title, string Content, string? TopicType);
    public record ReplyTopicReq(string Content);

    [Authorize]
    [HttpGet("my-courses")]
    public async Task<IActionResult> MyCourses()
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var members = await _db.CourseMembers
            .Where(m => m.UserId == uid && (m.IsEnrolled || m.IsFavorite || m.ProgressPercent > 0))
            .ToListAsync();
        var courseIds = members.Select(m => m.CourseId).ToList();
        var courses = await _db.Courses.Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        var tasks = await _db.ChapterTasks
            .Where(t => courseIds.Contains(t.CourseId))
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Id)
            .ToListAsync();
        var tasksByCourse = tasks
            .GroupBy(t => t.CourseId)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList());
        var lastHeartbeat = await _db.StudyHeartbeats
            .Where(h => h.UserId == uid)
            .OrderByDescending(h => h.RecordedAt)
            .FirstOrDefaultAsync();
        var submittedTaskIds = await _db.Homeworks
            .Where(h => h.UserId == uid)
            .Select(h => h.TaskId)
            .Distinct()
            .ToListAsync();
        var submittedTaskSet = submittedTaskIds.ToHashSet();

        DateTime SortKey(EduCourseMember m) =>
            lastHeartbeat != null && lastHeartbeat.CourseId == m.CourseId ? lastHeartbeat.RecordedAt : m.UpdatedAt;

        var items = members
            .Where(m => courses.ContainsKey(m.CourseId))
            .OrderByDescending(m => m.ProgressPercent < 100)
            .ThenByDescending(SortKey)
            .Select(m =>
            {
                var c = courses[m.CourseId];
                var courseTasks = tasksByCourse.GetValueOrDefault(c.Id) ?? [];
                var completedIds = JsonSerializer.Deserialize<List<int>>(m.CompletedTaskIdsJson) ?? [];
                var completedSet = completedIds.ToHashSet();
                var nextTask = courseTasks.FirstOrDefault(t => !completedSet.Contains(t.Id));
                var pendingHomeworkTasks = courseTasks
                    .Where(t => t.TaskType == "homework"
                        && !completedSet.Contains(t.Id)
                        && !submittedTaskSet.Contains(t.Id))
                    .ToList();
                var isLastCourse = lastHeartbeat != null && lastHeartbeat.CourseId == c.Id;
                var lastTask = isLastCourse
                    ? courseTasks.FirstOrDefault(t => t.Id == lastHeartbeat!.TaskId)
                    : null;
                var lastTaskIncomplete = lastTask != null && !completedSet.Contains(lastTask.Id);
                var continueTask = lastTaskIncomplete ? lastTask : nextTask;
                var continueMode = lastTaskIncomplete ? "resume" : nextTask != null ? "next" : "done";
                var firstHomework = pendingHomeworkTasks.FirstOrDefault();

                return new
                {
                    c.Id,
                    c.Code,
                    c.Title,
                    c.Category,
                    c.CourseType,
                    c.TeachingPlanName,
                    c.CoverUrl,
                    c.RequiredHours,
                    m.IsEnrolled,
                    m.IsFavorite,
                    m.ProgressPercent,
                    m.JoinedAt,
                    m.UpdatedAt,
                    totalTaskCount = courseTasks.Count,
                    completedTaskCount = courseTasks.Count(t => completedSet.Contains(t.Id)),
                    nextTaskId = nextTask?.Id,
                    nextTaskTitle = nextTask?.TaskTitle,
                    nextTaskChapterTitle = nextTask?.ChapterTitle,
                    nextTaskSectionTitle = nextTask?.SectionTitle,
                    continueTaskId = continueTask?.Id,
                    continueTaskTitle = continueTask?.TaskTitle,
                    continueTaskChapterTitle = continueTask?.ChapterTitle,
                    continueTaskSectionTitle = continueTask?.SectionTitle,
                    continueMode,
                    lastPositionSeconds = lastTaskIncomplete ? lastHeartbeat!.LastPositionSeconds : 0,
                    lastStudiedAt = isLastCourse ? lastHeartbeat!.RecordedAt : (DateTime?)null,
                    pendingHomeworkCount = pendingHomeworkTasks.Count,
                    nextHomeworkTaskId = firstHomework?.Id,
                    nextHomeworkTaskTitle = firstHomework?.TaskTitle
                };
            })
            .ToList();

        return Ok(items);
    }

    [Authorize]
    [HttpGet("task/{taskId:int}")]
    public async Task<IActionResult> TaskDetail(int taskId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var task = await _db.ChapterTasks.FindAsync(taskId);
        if (task == null) return NotFound();
        var course = await _db.Courses.FindAsync(task.CourseId);
        if (course == null) return NotFound();

        var canPreviewDraft = User.IsInRole("admin") ||
            (User.IsInRole("teacher") && course.TeacherId == AccessScopeService.GetUserId(User));
        if (!course.IsPublished && !canPreviewDraft) return NotFound(new { message = "课程不存在" });

        var allTasks = await _db.ChapterTasks.Where(t => t.CourseId == task.CourseId).OrderBy(t => t.SortOrder).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        var lastPos = await _db.StudyHeartbeats
            .Where(h => h.UserId == uid && h.TaskId == taskId)
            .OrderByDescending(h => h.RecordedAt)
            .Select(h => (int?)h.LastPositionSeconds)
            .FirstOrDefaultAsync() ?? 0;

        var member = await _db.CourseMembers.FirstOrDefaultAsync(m => m.CourseId == task.CourseId && m.UserId == uid);
        var completedIds = member == null ? [] : JsonSerializer.Deserialize<List<int>>(member.CompletedTaskIdsJson) ?? [];

        var questions = await _db.TaskQuestions
            .Where(q => q.TaskId == taskId)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        var myNotes = await _db.TaskNotes
            .Where(n => n.TaskId == taskId && n.UserId == uid)
            .OrderByDescending(n => n.UpdatedAt)
            .ToListAsync();

        var sharedNotes = await _db.TaskNotes
            .Where(n => n.CourseId == task.CourseId && n.IsSharedToClassmates)
            .OrderByDescending(n => n.UpdatedAt)
            .ToListAsync();

        var myHomeworks = await _db.Homeworks
            .Where(h => h.TaskId == taskId && h.UserId == uid)
            .OrderByDescending(h => h.SubmittedAt)
            .ToListAsync();

        var hwIds = myHomeworks.Select(h => h.Id).ToList();
        var appointments = await _db.FeedbackAppointments
            .Where(a => hwIds.Contains(a.HomeworkId))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        return Ok(new
        {
            course = new { course.Id, course.Code, course.Title, course.TeachingPlanName },
            task,
            tasks = allTasks.Select(t => new
            {
                t.Id,
                t.ChapterIndex,
                t.ChapterTitle,
                t.SectionTitle,
                t.TaskTitle,
                t.TaskType,
                t.DurationSeconds,
                t.Resolution,
                t.IsDemoLesson,
                t.LiveStatus,
                completed = completedIds.Contains(t.Id)
            }),
            lastPositionSeconds = lastPos,
            isCompleted = completedIds.Contains(taskId),
            questions = questions.Select(q => new
            {
                q.Id,
                q.Title,
                q.Content,
                q.CloudAttachmentName,
                q.CloudAttachmentUrl,
                q.ReplyContent,
                repliedByName = q.RepliedBy.HasValue ? users.GetValueOrDefault(q.RepliedBy.Value, "教师") : null,
                q.RepliedAt,
                authorName = users.GetValueOrDefault(q.UserId, "学员"),
                q.CreatedAt
            }),
            myNotes,
            sharedNotes = sharedNotes.Select(n => new
            {
                n.Id,
                n.TaskId,
                n.Content,
                authorName = users.GetValueOrDefault(n.UserId, "学友"),
                n.UpdatedAt
            }),
            myHomeworks,
            appointments
        });
    }

    [Authorize]
    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat([FromBody] HeartbeatReq req)
    {
        var uid = AccessScopeService.GetUserId(User);
        var user = await _db.Users.FindAsync(uid);
        var course = await _db.Courses.FindAsync(req.CourseId);
        if (course == null) return NotFound();
        var task = await _db.ChapterTasks.FindAsync(req.TaskId);
        if (task == null || task.CourseId != req.CourseId)
            return BadRequest(new { message = "学习任务与课程不匹配" });

        var delta = Math.Clamp(req.DeltaSeconds, 1, 300);
        _db.StudyHeartbeats.Add(new EduStudyHeartbeat
        {
            UserId = uid,
            CourseId = req.CourseId,
            TaskId = req.TaskId,
            DeltaSeconds = delta,
            LastPositionSeconds = req.LastPositionSeconds,
            DeviceType = string.IsNullOrWhiteSpace(req.DeviceType) ? "pc" : req.DeviceType,
            RecordedAt = DateTime.UtcNow
        });

        var member = await _db.CourseMembers.FirstOrDefaultAsync(m => m.CourseId == req.CourseId && m.UserId == uid);
        if (member == null)
        {
            // 观看和做任务不要求选课；下载权限仍由 IsEnrolled 单独控制。
            member = new EduCourseMember { CourseId = req.CourseId, UserId = uid, IsEnrolled = false };
            _db.CourseMembers.Add(member);
            _db.StudentActivities.Add(new EduStudentActivity
            {
                CourseId = req.CourseId,
                UserId = uid,
                ActionType = "start_study",
                Description = $"{user?.DisplayName ?? "学员"} 开始学习《{course.Title}》"
            });
        }

        var completedIds = JsonSerializer.Deserialize<List<int>>(member.CompletedTaskIdsJson) ?? [];
        if (req.MarkCompleted && !completedIds.Contains(req.TaskId))
        {
            completedIds.Add(req.TaskId);
            member.CompletedTaskIdsJson = JsonSerializer.Serialize(completedIds);
        }

        var totalTasks = await _db.ChapterTasks.CountAsync(t => t.CourseId == req.CourseId);
        member.ProgressPercent = totalTasks > 0 ? Math.Round(completedIds.Count * 100.0 / totalTasks, 1) : 100;
        member.UpdatedAt = DateTime.UtcNow;

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var metric = await _db.DailyMetrics.FirstOrDefaultAsync(m => m.StatDate == today);
        if (metric == null)
        {
            metric = new StatDailyMetric { StatDate = today, LoginCount = 1, ActiveLearnerCount = 1, OnlineDurationMinutes = Math.Max(1, delta / 60) };
            _db.DailyMetrics.Add(metric);
        }
        else
        {
            metric.OnlineDurationMinutes += Math.Max(1, (int)Math.Ceiling(delta / 60.0));
        }

        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, uid);

        return Ok(new { member.ProgressPercent, completedTaskIds = completedIds });
    }

    [Authorize]
    [HttpPost("questions")]
    public async Task<IActionResult> CreateQuestion([FromForm] int courseId, [FromForm] int taskId, [FromForm] string title, [FromForm] string content, [FromForm] IFormFile? attachment)
    {
        if (string.IsNullOrWhiteSpace(title)) return BadRequest(new { message = "问题标题不能为空" });
        var uid = AccessScopeService.GetUserId(User);
        var task = await _db.ChapterTasks.FindAsync(taskId);
        if (task == null || task.CourseId != courseId)
            return BadRequest(new { message = "学习任务与课程不匹配" });

        var attachName = "";
        var attachUrl = "";
        if (attachment != null && attachment.Length > 0)
        {
            var dir = Path.Combine(_env.ContentRootPath, "Storage", "attachments");
            Directory.CreateDirectory(dir);
            var safe = Path.GetFileName(attachment.FileName);
            var stored = $"qa_{uid}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{safe}";
            var full = Path.Combine(dir, stored);
            await using var fs = new FileStream(full, FileMode.Create);
            await attachment.CopyToAsync(fs);
            attachName = safe;
            attachUrl = $"/storage/attachments/{stored}";
        }

        var q = new EduTaskQuestion
        {
            CourseId = courseId,
            TaskId = taskId,
            UserId = uid,
            Title = title.Trim(),
            Content = content?.Trim() ?? "",
            CloudAttachmentName = attachName,
            CloudAttachmentUrl = attachUrl
        };
        _db.TaskQuestions.Add(q);
        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, uid);

        return Ok(q);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("questions/{qId:int}/reply")]
    public async Task<IActionResult> ReplyQuestion(int qId, [FromBody] ReplyQuestionReq req)
    {
        var q = await _db.TaskQuestions.FindAsync(qId);
        if (q == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, q.CourseId)) return Forbid();
        var uid = AccessScopeService.GetUserId(User);
        q.ReplyContent = req.ReplyContent;
        q.RepliedBy = uid;
        q.RepliedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(q);
    }

    [HttpGet("attachment-demo/{name}")]
    public IActionResult DemoAttachment(string name)
    {
        return File(Encoding.UTF8.GetBytes($"云附件示例：{name}\n用于展示[问答]上传云附件闭环功能。"), "text/plain", name);
    }

    [Authorize]
    [HttpPost("notes")]
    public async Task<IActionResult> SaveNote([FromBody] NoteReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Content)) return BadRequest(new { message = "笔记内容不能为空" });
        var uid = AccessScopeService.GetUserId(User);
        var task = await _db.ChapterTasks.FindAsync(req.TaskId);
        if (task == null || task.CourseId != req.CourseId)
            return BadRequest(new { message = "学习任务与课程不匹配" });

        var note = new EduTaskNote
        {
            CourseId = req.CourseId,
            TaskId = req.TaskId,
            UserId = uid,
            Content = req.Content.Trim(),
            IsSharedToClassmates = req.IsSharedToClassmates
        };
        _db.TaskNotes.Add(note);
        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, uid);
        return Ok(note);
    }

    [Authorize]
    [HttpGet("groups")]
    public async Task<IActionResult> Groups()
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var groups = await _db.Groups.ToListAsync();
        var myGroupIds = await _db.GroupMembers.Where(m => m.UserId == uid).Select(m => m.GroupId).ToListAsync();
        var topics = await _db.GroupTopics.OrderByDescending(t => t.CreatedAt).ToListAsync();
        var replies = await _db.GroupTopicReplies.OrderBy(r => r.CreatedAt).ToListAsync();
        var myFavIds = await _db.GroupTopicFavorites.Where(f => f.UserId == uid).Select(f => f.TopicId).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var courses = await _db.Courses.ToDictionaryAsync(c => c.Id, c => c.Title);
        var groupDict = groups.ToDictionary(g => g.Id, g => g.Name);

        var myRepliedTopicIds = replies.Where(r => r.AuthorId == uid).Select(r => r.TopicId).Distinct().ToHashSet();

        object MapTopic(EduGroupTopic t) => new
        {
            t.Id,
            t.GroupId,
            groupName = groupDict.GetValueOrDefault(t.GroupId, "实训小组"),
            t.CourseId,
            courseName = courses.GetValueOrDefault(t.CourseId, ""),
            t.AuthorId,
            authorName = users.GetValueOrDefault(t.AuthorId, "学员"),
            t.Title,
            t.Content,
            t.TopicType,
            isFavorited = myFavIds.Contains(t.Id),
            t.CreatedAt,
            replies = replies.Where(r => r.TopicId == t.Id).Select(r => new
            {
                r.Id,
                r.Content,
                authorName = users.GetValueOrDefault(r.AuthorId, "学员"),
                r.CreatedAt
            })
        };

        return Ok(new
        {
            allGroups = groups.Select(g => new { g.Id, g.Name, g.Description, g.CourseId, joined = myGroupIds.Contains(g.Id) }),
            joinedGroups = groups.Where(g => myGroupIds.Contains(g.Id)).Select(g => new { g.Id, g.Name, g.Description, g.CourseId }),
            myTopics = topics.Where(t => t.AuthorId == uid).Select(MapTopic),
            repliedTopics = topics.Where(t => myRepliedTopicIds.Contains(t.Id)).Select(MapTopic),
            favoritedTopics = topics.Where(t => myFavIds.Contains(t.Id)).Select(MapTopic),
            allTopics = topics.Select(MapTopic)
        });
    }

    [Authorize]
    [HttpPost("groups/{groupId:int}/join")]
    public async Task<IActionResult> JoinGroup(int groupId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await _db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid))
        {
            _db.GroupMembers.Add(new EduGroupMember { GroupId = groupId, UserId = uid });
            await _db.SaveChangesAsync();
        }
        return Ok(new { message = "已加入小组" });
    }

    [Authorize]
    [HttpPost("groups/{groupId:int}/topics")]
    public async Task<IActionResult> CreateTopic(int groupId, [FromBody] CreateTopicReq req)
    {
        var group = await _db.Groups.FindAsync(groupId);
        if (group == null) return NotFound();
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await _db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid))
            _db.GroupMembers.Add(new EduGroupMember { GroupId = groupId, UserId = uid });

        var topic = new EduGroupTopic
        {
            GroupId = groupId,
            CourseId = group.CourseId,
            AuthorId = uid,
            Title = req.Title.Trim(),
            Content = req.Content.Trim(),
            TopicType = string.IsNullOrWhiteSpace(req.TopicType) ? "话题" : req.TopicType
        };
        _db.GroupTopics.Add(topic);
        await _db.SaveChangesAsync();
        return Ok(topic);
    }

    [Authorize]
    [HttpPost("topics/{topicId:int}/reply")]
    public async Task<IActionResult> ReplyTopic(int topicId, [FromBody] ReplyTopicReq req)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var reply = new EduGroupTopicReply { TopicId = topicId, AuthorId = uid, Content = req.Content.Trim() };
        _db.GroupTopicReplies.Add(reply);
        await _db.SaveChangesAsync();
        return Ok(reply);
    }

    [Authorize]
    [HttpPost("topics/{topicId:int}/favorite")]
    public async Task<IActionResult> FavoriteTopic(int topicId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var existing = await _db.GroupTopicFavorites.FirstOrDefaultAsync(f => f.TopicId == topicId && f.UserId == uid);
        if (existing != null)
        {
            _db.GroupTopicFavorites.Remove(existing);
            await _db.SaveChangesAsync();
            return Ok(new { isFavorited = false });
        }
        _db.GroupTopicFavorites.Add(new EduGroupTopicFavorite { TopicId = topicId, UserId = uid });
        await _db.SaveChangesAsync();
        return Ok(new { isFavorited = true });
    }
}
