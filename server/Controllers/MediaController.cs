using System.Security.Claims;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/media")]
public class MediaController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly MediaTicketService _tickets;

    public MediaController(AppDbContext db, IWebHostEnvironment env, MediaTicketService tickets)
    {
        _db = db;
        _env = env;
        _tickets = tickets;
    }

    [Authorize]
    [HttpGet("tasks/{taskId:int}/ticket")]
    public async Task<IActionResult> TaskTicket(int taskId)
    {
        var task = await _db.ChapterTasks.FindAsync(taskId);
        if (task == null) return NotFound();
        if (string.IsNullOrWhiteSpace(task.MediaUrl)) return NotFound(new { message = "该课时暂无正式视频" });

        var course = await _db.Courses.FindAsync(task.CourseId);
        if (course == null) return NotFound();
        if (!CanAccessCourse(course)) return Forbid();

        var uid = AccessScopeService.GetUserId(User);
        var ticket = _tickets.Create(MediaTicketService.TaskMediaPurpose, taskId, uid, TimeSpan.FromHours(2));
        return Ok(new
        {
            url = $"/api/media/tasks/{taskId}/stream?ticket={Uri.EscapeDataString(ticket)}",
            expiresInSeconds = 7200
        });
    }

    [AllowAnonymous]
    [HttpGet("tasks/{taskId:int}/stream")]
    public async Task<IActionResult> StreamTask(int taskId, [FromQuery] string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket) ||
            !_tickets.TryValidate(ticket, MediaTicketService.TaskMediaPurpose, taskId, out _))
            return Unauthorized(new { message = "播放凭证无效或已过期" });

        var task = await _db.ChapterTasks.FindAsync(taskId);
        if (task == null || string.IsNullOrWhiteSpace(task.MediaUrl)) return NotFound();
        var fullPath = ResolveStoragePath(task.MediaUrl);
        if (fullPath == null || !System.IO.File.Exists(fullPath))
            return NotFound(new { message = "视频文件不存在" });

        return PhysicalFile(fullPath, ContentTypeFor(fullPath), enableRangeProcessing: true);
    }

    [Authorize]
    [HttpGet("files/{fileId:int}/ticket")]
    public async Task<IActionResult> FileTicket(int fileId)
    {
        var file = await _db.ResourceFiles.FindAsync(fileId);
        if (file == null) return NotFound();
        var course = await _db.Courses.FindAsync(file.CourseId);
        if (course == null) return NotFound();

        var uid = AccessScopeService.GetUserId(User);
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

        var ticket = _tickets.Create(MediaTicketService.FileDownloadPurpose, fileId, uid, TimeSpan.FromMinutes(10));
        return Ok(new
        {
            url = $"/api/media/files/{fileId}/download?ticket={Uri.EscapeDataString(ticket)}",
            fileName = file.FileName,
            expiresInSeconds = 600
        });
    }

    [AllowAnonymous]
    [HttpGet("files/{fileId:int}/download")]
    public async Task<IActionResult> Download(int fileId, [FromQuery] string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket) ||
            !_tickets.TryValidate(ticket, MediaTicketService.FileDownloadPurpose, fileId, out _))
            return Unauthorized(new { message = "下载凭证无效或已过期" });

        var file = await _db.ResourceFiles.FindAsync(fileId);
        if (file == null) return NotFound();
        var fullPath = ResolveStoragePath(file.StoragePath);
        if (fullPath == null || !System.IO.File.Exists(fullPath))
            return NotFound(new { message = "文件不存在" });

        return PhysicalFile(fullPath, "application/octet-stream", file.FileName, enableRangeProcessing: true);
    }

    private bool CanAccessCourse(EduCourse course)
    {
        if (User.IsInRole("admin")) return true;
        if (User.IsInRole("teacher"))
            return course.TeacherId == AccessScopeService.GetUserId(User);
        return course.IsPublished;
    }

    private string? ResolveStoragePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        var root = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "Storage"));
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('\\', '/')));
        if (!fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;
        return fullPath;
    }

    private static string ContentTypeFor(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".mp4" => "video/mp4",
            ".m4v" => "video/x-m4v",
            ".webm" => "video/webm",
            _ => "application/octet-stream"
        };
}
