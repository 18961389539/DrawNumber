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
    private readonly AccessScopeService _scope;

    public CoursesController(AppDbContext db, IWebHostEnvironment env, AccessScopeService scope)
    {
        _db = db;
        _env = env;
        _scope = scope;
    }

    public record CreateCourseReq(string Title, string Category, string CourseType, string TeachingPlanName, string Description, double RequiredHours, string? CoverUrl, DateTime? OpenStartAt, DateTime? OpenEndAt);
    public record CreateTaskReq(int ChapterIndex, string ChapterTitle, string SectionTitle, string TaskTitle, string TaskType, int DurationSeconds, bool IsDemoLesson, string? LiveStatus, string? ArticleContent);
    public record LiveStatusReq(string LiveStatus);
    public record BatchDeleteFilesReq(List<int> FileIds);
    public record AcceptanceStatusReq(string AcceptanceStatus);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] string? category, [FromQuery] bool? teachingOnly, [FromQuery] bool? publishedOnly)
    {
        var query = _db.Courses.AsQueryable();
        if (publishedOnly == true) query = query.Where(c => c.IsPublished);

        if (teachingOnly == true && User.Identity?.IsAuthenticated == true)
        {
            var role = User.FindFirstValue(ClaimTypes.Role);
            var uid = AccessScopeService.GetUserId(User);
            if (role == "teacher")
            {
                // 教师只管理本人授课课程；管理员保留全局视角。
                query = query.Where(c => c.TeacherId == uid);
            }
            else if (role != "admin")
            {
                return Forbid();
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
        var memberCounts = await _db.CourseMembers.Where(m => m.IsEnrolled)
            .GroupBy(m => m.CourseId).Select(g => new { g.Key, Cnt = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cnt);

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
        if (!course.IsPublished)
        {
            var canPreview = User.IsInRole("admin") ||
                (User.IsInRole("teacher") && course.TeacherId == AccessScopeService.GetUserId(User));
            if (!canPreview) return NotFound(new { message = "课程不存在" });
        }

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
            CoverUrl = string.IsNullOrWhiteSpace(req.CoverUrl) ? $"/api/portal/course-cover/{code}" : req.CoverUrl.Trim(),
            OpenStartAt = req.OpenStartAt?.ToUniversalTime() ?? DateTime.UtcNow,
            OpenEndAt = req.OpenEndAt?.ToUniversalTime() ?? DateTime.UtcNow.AddDays(180)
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
    [HttpPost("{id:int}/cover")]
    public async Task<IActionResult> UploadCover(int id, IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "请选择课程封面图片" });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".gif" or ".webp"))
            return BadRequest(new { message = "封面仅支持 JPG、PNG、GIF 或 WebP 格式" });

        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();

        var dir = Path.Combine(_env.ContentRootPath, "Storage", "covers");
        Directory.CreateDirectory(dir);
        var fileName = $"cover_{course.Code}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
        var fullPath = Path.Combine(dir, fileName);
        await using (var fs = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(fs);
        }

        course.CoverUrl = $"/storage/covers/{fileName}";
        await _db.SaveChangesAsync();
        return Ok(new { course.Id, coverUrl = course.CoverUrl });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();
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
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();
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
    [RequestSizeLimit(2L * 1024 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2L * 1024 * 1024 * 1024)]
    [HttpPost("{id:int}/tasks/{taskId:int}/media")]
    public async Task<IActionResult> UploadTaskMedia(int id, int taskId, IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "请选择视频文件" });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".mp4" or ".m4v" or ".webm"))
            return BadRequest(new { message = "视频仅支持 MP4、M4V 或 WebM 格式" });

        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();

        var task = await _db.ChapterTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.CourseId == id);
        if (task == null) return NotFound();

        var dir = Path.Combine(_env.ContentRootPath, "Storage", "videos", course.Code);
        Directory.CreateDirectory(dir);
        var storedName = $"{taskId}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
        var fullPath = Path.Combine(dir, storedName);
        await using (var fs = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(fs);
        }

        task.MediaUrl = $"videos/{course.Code}/{storedName}";
        task.Resolution = "1080P";
        await _db.SaveChangesAsync();
        return Ok(new { task.Id, task.MediaUrl, task.Resolution });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpPut("{id:int}/tasks/{taskId:int}/live-status")]
    public async Task<IActionResult> UpdateLiveStatus(int id, int taskId, [FromBody] LiveStatusReq req)
    {
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();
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
        var newlyEnrolled = false;
        if (member == null)
        {
            member = new EduCourseMember { CourseId = id, UserId = uid, IsEnrolled = true };
            _db.CourseMembers.Add(member);
            newlyEnrolled = true;
        }
        else if (!member.IsEnrolled)
        {
            member.IsEnrolled = true;
            member.UpdatedAt = DateTime.UtcNow;
            newlyEnrolled = true;
        }

        if (newlyEnrolled)
        {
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
            // 收藏不等于选课：仅创建收藏记录，下载权限仍要求 IsEnrolled。
            member = new EduCourseMember { CourseId = id, UserId = uid, IsEnrolled = false, IsFavorite = true };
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
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (!course.IsPublished)
        {
            var canPreview = User.IsInRole("admin") ||
                (User.IsInRole("teacher") && course.TeacherId == AccessScopeService.GetUserId(User));
            if (!canPreview) return NotFound(new { message = "课程不存在" });
        }

        var files = await _db.ResourceFiles.Where(f => f.CourseId == id).OrderBy(f => f.Id).ToListAsync();
        return Ok(files);
    }

    [Authorize(Roles = "teacher,admin")]
    [RequestSizeLimit(2L * 1024 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2L * 1024 * 1024 * 1024)]
    [HttpPost("{id:int}/files/batch")]
    public async Task<IActionResult> BatchUploadFiles(int id, [FromForm] List<IFormFile> files, [FromForm] string? fileCategory)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();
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

            // 边写盘边计算 SHA-256，避免大工程包整包进入内存。
            using var sha256 = SHA256.Create();
            await using (var fs = new FileStream(fullPath, FileMode.Create))
            await using (var crypto = new CryptoStream(fs, sha256, CryptoStreamMode.Write, leaveOpen: true))
            {
                await f.CopyToAsync(crypto);
                await crypto.FlushFinalBlockAsync();
            }
            var sha = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();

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
    [HttpPut("{id:int}/files/{fileId:int}/acceptance")]
    public async Task<IActionResult> UpdateFileAcceptance(int id, int fileId, [FromBody] AcceptanceStatusReq req)
    {
        var allowed = new[] { "待验收", "模拟资源", "正式资源", "已验收" };
        if (!allowed.Contains(req.AcceptanceStatus))
            return BadRequest(new { message = "验收状态仅支持：待验收、模拟资源、正式资源、已验收" });
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();

        var file = await _db.ResourceFiles.FirstOrDefaultAsync(f => f.Id == fileId && f.CourseId == id);
        if (file == null) return NotFound();
        file.AcceptanceStatus = req.AcceptanceStatus;
        await _db.SaveChangesAsync();
        return Ok(new { file.Id, file.AcceptanceStatus });
    }

    [Authorize(Roles = "teacher,admin")]
    [HttpDelete("{id:int}/files/batch")]
    public async Task<IActionResult> BatchDeleteFiles(int id, [FromBody] BatchDeleteFilesReq req)
    {
        if (req.FileIds == null || req.FileIds.Count == 0) return BadRequest(new { message = "请选择要删除的文件" });
        if (!await _scope.CanManageCourseAsync(User, id)) return Forbid();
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

    [Authorize]
    [HttpGet("files/{fileId:int}/download")]
    public async Task<IActionResult> DownloadFile(int fileId)
    {
        var file = await _db.ResourceFiles.FindAsync(fileId);
        if (file == null) return NotFound();

        var course = await _db.Courses.FindAsync(file.CourseId);
        if (course == null) return NotFound();

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = User.FindFirstValue(ClaimTypes.Role);

        if (role != "admin")
        {
            if (role == "teacher")
            {
                if (course.TeacherId != uid)
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "仅课程负责教师可下载该课程资料" });
            }
            else
            {
                if (!course.IsPublished)
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "课程尚未发布，暂时不能下载资料" });

                var enrolled = await _db.CourseMembers
                    .AnyAsync(m => m.CourseId == course.Id && m.UserId == uid && m.IsEnrolled);
                if (!enrolled)
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "请先加入课程后再下载该资料" });
            }
        }

        var full = Path.Combine(_env.ContentRootPath, "Storage", file.StoragePath);
        if (!System.IO.File.Exists(full)) return NotFound(new { message = "文件不存在" });
        return PhysicalFile(full, "application/octet-stream", file.FileName, enableRangeProcessing: true);
    }
}
