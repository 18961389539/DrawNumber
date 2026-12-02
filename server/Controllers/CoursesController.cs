using System.Security.Claims;
using System.Security.Cryptography;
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
public class CoursesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public CoursesController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public record CreateCourseReq(string Title, string Category, string CourseType, string TeachingPlanName, string Description, double RequiredHours);
    public record CreateTaskReq(int ChapterIndex, string ChapterTitle, string SectionTitle, string TaskTitle, string TaskType, int DurationSeconds, bool IsDemoLesson, string? LiveStatus, string? ArticleContent);
    public record LiveStatusReq(string LiveStatus);
    public record BatchDeleteFilesReq(List<int> FileIds);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] string? category, [FromQuery] bool? teachingOnly, [FromQuery] bool? publishedOnly)
    {
        var query = _db.Courses.AsQueryable();
        if (publishedOnly == true) query = query.Where(c => c.IsPublished);

        if (teachingOnly == true && User.Identity?.IsAuthenticated == true)
        {
            var role = User.FindFirstValue(ClaimTypes.Role);
            var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (role == "teacher")
            {
                // Allow teachers to view/manage courses they teach (or all if co-teaching)
                query = query.Where(c => c.TeacherId == uid || role == "teacher");
            }
        }

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(c => c.Title.Contains(keyword) || c.Code.Contains(keyword) || c.TeachingPlanName.Contains(keyword));
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(c => c.Category == category);

        var courses = await query.OrderBy(c => c.Id).ToListAsync();
        var teachers = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var taskCounts = await _db.ChapterTasks.GroupBy(t => t.CourseId).Select(g => new { g.Key, Cnt = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cnt);
        var fileCounts = await _db.ResourceFiles.GroupBy(f => f.CourseId).Select(g => new { g.Key, Cnt = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cnt);
        var memberCounts = await _db.CourseMembers.GroupBy(m => m.CourseId).Select(g => new { g.Key, Cnt = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cnt);

        return Ok(courses.Select(c => new
        {
            c.Id,
            c.Code,
            c.Title,
            c.Category,
            c.CourseType,
            c.TeachingPlanName,
            c.Description,
            c.CoverUrl,
            c.RequiredHours,
            c.IsPublished,
            c.TeacherId,
            teacherName = teachers.GetValueOrDefault(c.TeacherId, "实训导师"),
            taskCount = taskCounts.GetValueOrDefault(c.Id, 0),
            fileCount = fileCounts.GetValueOrDefault(c.Id, 0),
            studentCount = memberCounts.GetValueOrDefault(c.Id, 0),
            c.OpenStartAt,
            c.OpenEndAt
        }));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound(new { message = "课程不存在" });

        var teacher = await _db.Users.FindAsync(course.TeacherId);
        var tasks = await _db.ChapterTasks.Where(t => t.CourseId == id).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync();
        var resources = await _db.ResourceFiles.Where(r => r.CourseId == id).OrderBy(r => r.Id).ToListAsync();
        var activities = await _db.StudentActivities.Where(a => a.CourseId == id).OrderByDescending(a => a.CreatedAt).Take(15).ToListAsync();

        var topics = await _db.GroupTopics.Where(t => t.CourseId == id).OrderByDescending(t => t.CreatedAt).Take(20).ToListAsync();
        var users = await _db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var replyCounts = await _db.GroupTopicReplies.GroupBy(r => r.TopicId).Select(g => new { g.Key, Cnt = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cnt);

        var sharedNotes = await _db.TaskNotes
            .Where(n => n.CourseId == id && n.IsSharedToClassmates)
            .OrderByDescending(n => n.UpdatedAt)
            .ToListAsync();

        EduCourseMember? member = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            member = await _db.CourseMembers.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == uid);
        }

        var origin = $"{Request.Scheme}://{Request.Host}";
        var qrUrl = $"{origin}/mobile/course/{course.Id}";
        var qrSvgDataUri = QrService.GenerateSvgDataUri(qrUrl);

        return Ok(new
        {
            course = new
            {
                course.Id,
                course.Code,
                course.Title,
                course.Category,
                course.CourseType,
                course.TeachingPlanName,
                course.Description,
                course.CoverUrl,
                course.RequiredHours,
                course.IsPublished,
                course.TeacherId,
                teacherName = teacher?.DisplayName ?? "实训导师",
                qrTargetUrl = qrUrl,
                qrCodeDataUri = qrSvgDataUri
            },
            tasks,
            resources,
            activities,
            discussions = topics.Select(t => new
            {
                t.Id,
                t.GroupId,
                t.Title,
                t.Content,
                t.TopicType,
                authorName = users.GetValueOrDefault(t.AuthorId, "学员"),
                replyCount = replyCounts.GetValueOrDefault(t.Id, 0),
                t.CreatedAt
            }),
            sharedNotes = sharedNotes.Select(n => new
            {
                n.Id,
                n.TaskId,
                n.Content,
                authorName = users.GetValueOrDefault(n.UserId, "学友"),
                n.UpdatedAt
            }),
            myMembership = member == null ? null : new
            {
                member.IsEnrolled,
                member.IsFavorite,
                member.ProgressPercent,
                completedTaskIds = JsonSerializer.Deserialize<List<int>>(member.CompletedTaskIdsJson) ?? []
            }
        });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCourseReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { message = "课程名称不能为空" });
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var count = await _db.Courses.CountAsync() + 1;
        var code = $"C-{count:02d}";
        while (await _db.Courses.AnyAsync(c => c.Code == code))
        {
            count++;
            code = $"C-{count:02d}";
        }

        var course = new EduCourse
        {
            Code = code,
            Title = req.Title.Trim(),
            Category = string.IsNullOrWhiteSpace(req.Category) ? "数字绘画实训" : req.Category.Trim(),
            CourseType = string.IsNullOrWhiteSpace(req.CourseType) ? "录播实训课" : req.CourseType.Trim(),
            TeachingPlanName = string.IsNullOrWhiteSpace(req.TeachingPlanName) ? "2026数字绘画实训教学计划" : req.TeachingPlanName.Trim(),
            Description = req.Description?.Trim() ?? "",
            RequiredHours = req.RequiredHours > 0 ? req.RequiredHours : 2.0,
            IsPublished = false,
            TeacherId = uid,
            CoverUrl = $"/api/portal/course-cover/{code}"
        };
        _db.Courses.Add(course);
        await _db.SaveChangesAsync();

        _db.CoursePlans.Add(new EduCoursePlan
        {
            CourseId = course.Id,
            PlanName = course.TeachingPlanName,
            QrTargetPath = $"/mobile/course/{course.Id}",
            TrainingProjectCount = course.CourseType == "培训项目" ? 1 : 0,
            OfflineClassCount = course.CourseType == "线下课程" ? 1 : 0
        });
        _db.ChapterTasks.Add(new EduChapterTask
        {
            CourseId = course.Id,
            ChapterIndex = 1,
            ChapterTitle = "第一章 课程导学",
            SectionTitle = "第一节 课程目标与数位板准备",
            TaskTitle = $"{course.Title} - 导学视频（1080P）",
            TaskType = "video",
            DurationSeconds = 1800,
            Resolution = "1080P",
            SortOrder = 1
        });
        await _db.SaveChangesAsync();

        return Ok(course);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        course.IsPublished = true;
        await _db.SaveChangesAsync();
        return Ok(new { message = "课程已发布到平台前台", course.Id, course.IsPublished });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("{id:int}/tasks")]
    public async Task<IActionResult> AddTask(int id, [FromBody] CreateTaskReq req)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        var nextOrder = (await _db.ChapterTasks.Where(t => t.CourseId == id).MaxAsync(t => (int?)t.SortOrder) ?? 0) + 1;
        var task = new EduChapterTask
        {
            CourseId = id,
            ChapterIndex = req.ChapterIndex > 0 ? req.ChapterIndex : 1,
            ChapterTitle = req.ChapterTitle,
            SectionTitle = req.SectionTitle,
            TaskTitle = req.TaskTitle,
            TaskType = req.TaskType,
            DurationSeconds = req.DurationSeconds > 0 ? req.DurationSeconds : 1800,
            Resolution = "1080P",
            IsDemoLesson = req.IsDemoLesson,
            LiveStatus = req.TaskType == "live" ? (req.LiveStatus ?? "未开始") : "",
            ArticleContent = req.ArticleContent ?? "",
            SortOrder = nextOrder
        };
        _db.ChapterTasks.Add(task);
        await _db.SaveChangesAsync();
        return Ok(task);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPut("{id:int}/tasks/{taskId:int}/live-status")]
    public async Task<IActionResult> UpdateLiveStatus(int id, int taskId, [FromBody] LiveStatusReq req)
    {
        var task = await _db.ChapterTasks.FirstOrDefaultAsync(t => t.CourseId == id && t.Id == taskId);
        if (task == null) return NotFound();
        task.LiveStatus = req.LiveStatus;
        await _db.SaveChangesAsync();
        return Ok(task);
    }

    [Authorize]
    [HttpPost("{id:int}/enroll")]
    public async Task<IActionResult> Enroll(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);

        var member = await _db.CourseMembers.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == uid);
        if (member == null)
        {
            member = new EduCourseMember { CourseId = id, UserId = uid, IsEnrolled = true };
            _db.CourseMembers.Add(member);
            _db.StudentActivities.Add(new EduStudentActivity
            {
                CourseId = id,
                UserId = uid,
                ActionType = "join_course",
                Description = $"{user?.DisplayName ?? "学员"} 加入课程《{course.Title}》"
            });
            await _db.SaveChangesAsync();
        }
        return Ok(new { message = "已加入课程", member });
    }

    [Authorize]
    [HttpPost("{id:int}/favorite")]
    public async Task<IActionResult> ToggleFavorite(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);

        var member = await _db.CourseMembers.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == uid);
        if (member == null)
        {
            member = new EduCourseMember { CourseId = id, UserId = uid, IsEnrolled = true, IsFavorite = true };
            _db.CourseMembers.Add(member);
        }
        else
        {
            member.IsFavorite = !member.IsFavorite;
            member.UpdatedAt = DateTime.UtcNow;
        }

        if (member.IsFavorite)
        {
            _db.StudentActivities.Add(new EduStudentActivity
            {
                CourseId = id,
                UserId = uid,
                ActionType = "favorite_course",
                Description = $"{user?.DisplayName ?? "学员"} 收藏课程《{course.Title}》"
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new { isFavorite = member.IsFavorite });
    }

    [HttpGet("{id:int}/files")]
    public async Task<IActionResult> ListFiles(int id)
    {
        var files = await _db.ResourceFiles.Where(f => f.CourseId == id).OrderBy(f => f.Id).ToListAsync();
        return Ok(files);
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("{id:int}/files/batch")]
    public async Task<IActionResult> BatchUploadFiles(int id, [FromForm] List<IFormFile> files, [FromForm] string? fileCategory)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (files == null || files.Count == 0) return BadRequest(new { message = "请至少选择一个文件" });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var cat = string.IsNullOrWhiteSpace(fileCategory) ? "courseware" : fileCategory;
        var dir = Path.Combine(_env.ContentRootPath, "Storage", "packs");
        Directory.CreateDirectory(dir);

        var created = new List<EduResourceFile>();
        foreach (var f in files)
        {
            var safeName = Path.GetFileName(f.FileName);
            var storedName = $"{course.Code}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{safeName}";
            var relPath = Path.Combine("packs", storedName);
            var fullPath = Path.Combine(_env.ContentRootPath, "Storage", relPath);

            await using (var fs = new FileStream(fullPath, FileMode.Create))
            {
                await f.CopyToAsync(fs);
            }

            var bytes = await System.IO.File.ReadAllBytesAsync(fullPath);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

            var entity = new EduResourceFile
            {
                CourseId = id,
                PackCode = $"UP-{course.Code}-{Random.Shared.Next(100, 999)}",
                Title = safeName,
                FileCategory = cat,
                FileName = safeName,
                FileFormat = Path.GetExtension(safeName),
                SoftwareVersion = "教师批量上传",
                FileSizeBytes = f.Length,
                Sha256Hash = sha,
                StoragePath = relPath,
                UploadedBy = uid
            };
            _db.ResourceFiles.Add(entity);
            created.Add(entity);
        }
        await _db.SaveChangesAsync();
        return Ok(new { message = $"成功批量上传 {created.Count} 个课程文件", files = created });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpDelete("{id:int}/files/batch")]
    public async Task<IActionResult> BatchDeleteFiles(int id, [FromBody] BatchDeleteFilesReq req)
    {
        if (req.FileIds == null || req.FileIds.Count == 0) return BadRequest(new { message = "请选择要删除的文件" });
        var targets = await _db.ResourceFiles.Where(f => f.CourseId == id && req.FileIds.Contains(f.Id)).ToListAsync();
        foreach (var f in targets)
        {
            var full = Path.Combine(_env.ContentRootPath, "Storage", f.StoragePath);
            if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
        }
        _db.ResourceFiles.RemoveRange(targets);
        await _db.SaveChangesAsync();
        return Ok(new { deletedCount = targets.Count });
    }

    [HttpGet("files/{fileId:int}/download")]
    public async Task<IActionResult> DownloadFile(int fileId)
    {
        var file = await _db.ResourceFiles.FindAsync(fileId);
        if (file == null) return NotFound();
        var full = Path.Combine(_env.ContentRootPath, "Storage", file.StoragePath);
        if (!System.IO.File.Exists(full)) return NotFound(new { message = "文件不存在" });
        return PhysicalFile(full, "application/octet-stream", file.FileName);
    }
}
