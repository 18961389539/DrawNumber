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
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtService _jwt;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;
    private static readonly string[] AllowedAvatarExts = [".jpg", ".jpeg", ".gif", ".png"];

    public AuthController(AppDbContext db, JwtService jwt, IWebHostEnvironment env, IConfiguration config)
    {
        _db = db;
        _jwt = jwt;
        _env = env;
        _config = config;
    }

    public record LoginReq(string Account, string Password);
    public record RegisterReq(string Username, string Email, string Password, string DisplayName, int? DepartmentId);
    public record UpdateProfileReq(string DisplayName, string Bio, int? DepartmentId);
    public record ChangePasswordReq(string CurrentPassword, string NewPassword);

    [HttpGet("demo-accounts")]
    public IActionResult DemoAccounts()
    {
        var demoEnabled = _config.GetValue<bool?>("Seed:DemoData") ?? _env.IsDevelopment();
        if (!demoEnabled) return NotFound(new { message = "演示账号未启用" });

        return Ok(new[]
        {
            new { role = "student", label = "学生端演示（陈浩然）", account = "student1", password = "Student123!" },
            new { role = "teacher", label = "教师端演示（张明远老师）", account = "teacher1", password = "Teacher123!" },
            new { role = "admin", label = "管理员后台演示", account = "admin", password = "Admin123!" }
        });
    }

    [HttpGet("departments")]
    public async Task<IActionResult> Departments()
    {
        var depts = await _db.Departments.OrderBy(d => d.Id).Select(d => new { d.Id, d.Name }).ToListAsync();
        return Ok(depts);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginReq req)
    {
        var acc = req.Account?.Trim() ?? "";
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == acc || u.Email == acc);
        if (user == null || !PasswordHelper.Verify(req.Password ?? "", user.PasswordHash))
        {
            return Unauthorized(new { message = "账号或密码错误" });
        }

        user.IsOnline = true;
        user.LastLoginAt = DateTime.UtcNow;

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var metric = await _db.DailyMetrics.FirstOrDefaultAsync(m => m.StatDate == today);
        if (metric == null)
        {
            metric = new StatDailyMetric { StatDate = today, LoginCount = 1, ActiveLearnerCount = 1 };
            _db.DailyMetrics.Add(metric);
        }
        else
        {
            metric.LoginCount += 1;
        }
        await _db.SaveChangesAsync();

        var dept = await _db.Departments.FindAsync(user.DepartmentId);
        var token = _jwt.GenerateToken(user);
        return Ok(new
        {
            token,
            user = new
            {
                user.Id,
                user.Username,
                user.Email,
                user.DisplayName,
                user.Role,
                user.StudentPermission,
                user.DepartmentId,
                departmentName = dept?.Name ?? "数字媒体学院",
                user.AvatarUrl,
                user.Bio
            }
        });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterReq req)
    {
        var username = req.Username?.Trim() ?? "";
        var email = req.Email?.Trim() ?? "";
        var displayName = string.IsNullOrWhiteSpace(req.DisplayName) ? username : req.DisplayName.Trim();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { message = "用户名、邮箱地址和密码不能为空" });

        if (await _db.Users.AnyAsync(u => u.Username == username || u.Email == email))
            return Conflict(new { message = "用户名或邮箱地址已存在" });

        var deptId = req.DepartmentId ?? (await _db.Departments.Select(d => d.Id).FirstOrDefaultAsync());
        if (deptId == 0) deptId = 1;

        var user = new SysUser
        {
            Username = username,
            Email = email,
            DisplayName = displayName,
            PasswordHash = PasswordHelper.Hash(req.Password),
            Role = "student",
            StudentPermission = "标准实训权限",
            DepartmentId = deptId,
            Bio = "新注册数字绘画实训学员",
            IsOnline = true,
            LastLoginAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await EvaluationService.RecalculateAsync(_db, user.Id);
        var dept = await _db.Departments.FindAsync(user.DepartmentId);
        var token = _jwt.GenerateToken(user);
        return Ok(new
        {
            token,
            user = new
            {
                user.Id,
                user.Username,
                user.Email,
                user.DisplayName,
                user.Role,
                user.StudentPermission,
                user.DepartmentId,
                departmentName = dept?.Name ?? "数字媒体学院",
                user.AvatarUrl,
                user.Bio
            }
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);
        if (user == null) return NotFound();
        var dept = await _db.Departments.FindAsync(user.DepartmentId);
        var depts = await _db.Departments.ToListAsync();
        return Ok(new
        {
            user.Id,
            user.Username,
            user.Email,
            user.DisplayName,
            user.Role,
            user.StudentPermission,
            user.DepartmentId,
            departmentName = dept?.Name ?? "数字媒体学院",
            user.AvatarUrl,
            user.Bio,
            user.LastLoginAt,
            departments = depts
        });
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileReq req)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);
        if (user == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.DisplayName)) user.DisplayName = req.DisplayName.Trim();
        user.Bio = req.Bio ?? user.Bio;
        if (req.DepartmentId.HasValue && await _db.Departments.AnyAsync(d => d.Id == req.DepartmentId.Value))
            user.DepartmentId = req.DepartmentId.Value;

        await _db.SaveChangesAsync();
        return Ok(new { message = "个人主页信息已更新", user.DisplayName, user.Bio, user.DepartmentId });
    }

    [Authorize]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordReq req)
    {
        if (string.IsNullOrWhiteSpace(req.CurrentPassword) || string.IsNullOrWhiteSpace(req.NewPassword))
            return BadRequest(new { message = "请输入当前密码和新密码" });
        if (req.NewPassword.Trim().Length < 6)
            return BadRequest(new { message = "新密码至少 6 位" });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);
        if (user == null) return NotFound();
        if (!PasswordHelper.Verify(req.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "当前密码不正确" });

        user.PasswordHash = PasswordHelper.Hash(req.NewPassword.Trim());
        await _db.SaveChangesAsync();
        return Ok(new { message = "密码已更新" });
    }

    [Authorize]
    [HttpPost("avatar")]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "请选择头像图片" });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedAvatarExts.Contains(ext))
            return BadRequest(new { message = "头像图片仅支持 JPG、GIF 或 PNG 格式" });

        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(uid);
        if (user == null) return NotFound();

        var avatarDir = Path.Combine(_env.ContentRootPath, "Storage", "avatars");
        Directory.CreateDirectory(avatarDir);
        var fileName = $"avatar_{uid}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
        var fullPath = Path.Combine(avatarDir, fileName);
        await using (var fs = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(fs);
        }

        user.AvatarUrl = $"/storage/avatars/{fileName}";
        await _db.SaveChangesAsync();
        return Ok(new { avatarUrl = user.AvatarUrl });
    }
}
