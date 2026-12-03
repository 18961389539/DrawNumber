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
[Authorize(Roles = "admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private static readonly string[] AllowedAvatarExts = [".jpg", ".jpeg", ".gif", ".png"];

    public AdminController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public record NoticeReq(string Title, string Content, string NoticeType);
    public record AddStudentReq(string Email, string DisplayName, string Password, string ConfirmPassword, string StudentPermission, int? DepartmentId);
    public record ResetPasswordReq(string NewPassword);

    [HttpGet("overview")]
    [AllowAnonymous]
    public async Task<IActionResult> Overview()
    {
        var notices = await _db.Notices.OrderByDescending(n => n.CreatedAt).ToListAsync();
        var onlineCount = await _db.Users.CountAsync(u => u.IsOnline);
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var yesterday = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");

        var todayMetric = await _db.DailyMetrics.FirstOrDefaultAsync(m => m.StatDate == today);
        var yesterdayMetric = await _db.DailyMetrics.FirstOrDefaultAsync(m => m.StatDate == yesterday);
        var history = await _db.DailyMetrics.OrderByDescending(m => m.StatDate).Take(14).ToListAsync();

        return Ok(new
        {
            notices,
            currentOnlineCount = onlineCount,
            todayLoginCount = todayMetric?.LoginCount ?? 0,
            yesterdayLoginCount = yesterdayMetric?.LoginCount ?? 0,
            history
        });
    }

    [HttpPost("notices")]
    public async Task<IActionResult> CreateNotice([FromBody] NoticeReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { message = "公告标题不能为空" });
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var notice = new SysNotice
        {
            Title = req.Title.Trim(),
            Content = req.Content?.Trim() ?? "",
            NoticeType = string.IsNullOrWhiteSpace(req.NoticeType) ? "upgrade" : req.NoticeType
        };
        notice.CreatedBy = uid;
        _db.Notices.Add(notice);
        await _db.SaveChangesAsync();
        return Ok(notice);
    }

    [HttpDelete("notices/{id:int}")]
    public async Task<IActionResult> DeleteNotice(int id)
    {
        var n = await _db.Notices.FindAsync(id);
        if (n == null) return NotFound();
        _db.Notices.Remove(n);
        await _db.SaveChangesAsync();
        return Ok(new { deleted = true });
    }

    [HttpGet("students")]
    public async Task<IActionResult> ListStudents(
        [FromQuery] string? keyword,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Users.Where(u => u.Role == "student");
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(u => u.DisplayName.Contains(keyword) || u.Email.Contains(keyword) || u.Username.Contains(keyword));

        var total = await query.CountAsync();
        var list = await query
            .OrderByDescending(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        var depts = await _db.Departments.ToDictionaryAsync(d => d.Id, d => d.Name);
        var allDepts = await _db.Departments.ToListAsync();

        return Ok(new
        {
            departments = allDepts,
            total,
            page,
            pageSize,
            students = list.Select(u => new
            {
                u.Id,
                u.Username,
                u.Email,
                u.DisplayName,
                u.StudentPermission,
                u.DepartmentId,
                departmentName = depts.GetValueOrDefault(u.DepartmentId, ""),
                u.AvatarUrl,
                u.IsOnline,
                u.LastLoginAt,
                u.CreatedAt
            })
        });
    }

    [HttpPost("students")]
    public async Task<IActionResult> AddStudent([FromBody] AddStudentReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.DisplayName) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { message = "邮箱地址、学生名、密码均为必填项" });

        if (req.Password != req.ConfirmPassword)
            return BadRequest(new { message = "两次输入的密码不一致" });

        var email = req.Email.Trim();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "该邮箱地址已存在" });

        var baseUsername = email.Contains('@') ? email.Split('@')[0] : email;
        var username = baseUsername;
        var idx = 1;
        while (await _db.Users.AnyAsync(u => u.Username == username)) username = $"{baseUsername}_{idx++}";

        var deptId = req.DepartmentId ?? await _db.Departments.Select(d => d.Id).FirstOrDefaultAsync();
        var user = new SysUser
        {
            Username = username,
            Email = email,
            DisplayName = req.DisplayName.Trim(),
            PasswordHash = PasswordHelper.Hash(req.Password),
            Role = "student",
            StudentPermission = string.IsNullOrWhiteSpace(req.StudentPermission) ? "标准实训权限" : req.StudentPermission,
            DepartmentId = deptId > 0 ? deptId : 1,
            Bio = "教务后台添加的实训学员"
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await EvaluationService.RecalculateAsync(_db, user.Id);

        return Ok(new { user.Id, user.Username, user.Email, user.DisplayName, user.StudentPermission, user.DepartmentId });
    }

    [HttpGet("students/import-template")]
    public IActionResult DownloadTemplate()
    {
        var path = Path.Combine(_env.ContentRootPath, "Storage", "templates", "student_import_template.xlsx");
        ExcelService.EnsureStudentTemplate(path);
        return PhysicalFile(path, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "学生批量导入实例模板.xlsx");
    }

    [HttpPost("students/batch-import")]
    public async Task<IActionResult> BatchImport([FromForm] IFormFile file, [FromForm] string conflictStrategy = "skip")
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "请上传 Excel (.xlsx) 文件" });
        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "请上传 .xlsx 格式 Excel 文件" });

        await using var stream = file.OpenReadStream();
        var result = await ExcelService.ImportStudentsAsync(_db, stream, conflictStrategy);
        return Ok(result);
    }

    [HttpPost("students/{id:int}/avatar")]
    public async Task<IActionResult> UpdateStudentAvatar(int id, IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "请选择头像文件" });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedAvatarExts.Contains(ext))
            return BadRequest(new { message = "仅支持 JPG、GIF 或 PNG 格式头像图片" });

        var student = await _db.Users.FindAsync(id);
        if (student == null) return NotFound();

        var dir = Path.Combine(_env.ContentRootPath, "Storage", "avatars");
        Directory.CreateDirectory(dir);
        var fileName = $"stu_avatar_{id}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
        var fullPath = Path.Combine(dir, fileName);
        await using (var fs = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(fs);
        }

        student.AvatarUrl = $"/storage/avatars/{fileName}";
        await _db.SaveChangesAsync();
        return Ok(new { avatarUrl = student.AvatarUrl });
    }

    [HttpPost("students/{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordReq req)
    {
        if (string.IsNullOrWhiteSpace(req.NewPassword)) return BadRequest(new { message = "新密码不能为空" });
        var student = await _db.Users.FindAsync(id);
        if (student == null) return NotFound();

        student.PasswordHash = PasswordHelper.Hash(req.NewPassword);
        await _db.SaveChangesAsync();
        return Ok(new { message = $"已为学生 {student.DisplayName} 重置密码" });
    }

    [HttpGet("ops-stats")]
    public async Task<IActionResult> OpsStats([FromQuery] string range = "this_month", [FromQuery] string? startDate = null, [FromQuery] string? endDate = null)
    {
        var list = await FilterMetricsAsync(range, startDate, endDate);
        return Ok(new
        {
            range,
            totalLogins = list.Sum(m => m.LoginCount),
            avgActiveLearners = list.Count > 0 ? Math.Round(list.Average(m => m.ActiveLearnerCount), 1) : 0,
            totalDurationMinutes = list.Sum(m => m.OnlineDurationMinutes),
            items = list
        });
    }

    [HttpGet("ops-stats/export")]
    public async Task<IActionResult> ExportOpsStats([FromQuery] string range = "this_month", [FromQuery] string? startDate = null, [FromQuery] string? endDate = null)
    {
        var list = await FilterMetricsAsync(range, startDate, endDate);
        var bytes = ExcelService.ExportDailyStatsExcel(list);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"运维数据统计明细_{range}.xlsx");
    }

    private async Task<List<StatDailyMetric>> FilterMetricsAsync(string range, string? startDate, string? endDate)
    {
        var now = DateTime.UtcNow.Date;
        DateTime start;
        DateTime end = now;

        switch (range)
        {
            case "last_month":
                var firstThisMonth = new DateTime(now.Year, now.Month, 1);
                start = firstThisMonth.AddMonths(-1);
                end = firstThisMonth.AddDays(-1);
                break;
            case "last_3_months":
                start = now.AddDays(-89);
                break;
            case "custom" when DateTime.TryParse(startDate, out var cs) && DateTime.TryParse(endDate, out var ce):
                start = cs.Date;
                end = ce.Date;
                break;
            default: // this_month
                start = new DateTime(now.Year, now.Month, 1);
                break;
        }

        var sStr = start.ToString("yyyy-MM-dd");
        var eStr = end.ToString("yyyy-MM-dd");
        return await _db.DailyMetrics
            .Where(m => string.Compare(m.StatDate, sStr) >= 0 && string.Compare(m.StatDate, eStr) <= 0)
            .OrderBy(m => m.StatDate)
            .ToListAsync();
    }
}
