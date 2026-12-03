using System.IdentityModel.Tokens.Jwt;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/health")]
[AllowAnonymous]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly JwtService _jwt;

    public HealthController(AppDbContext db, IWebHostEnvironment env, JwtService jwt)
    {
        _db = db;
        _env = env;
        _jwt = jwt;
    }

    // 轻量存活探针：不访问数据库，仅确认进程可响应。
    [HttpGet]
    public IActionResult Live() => Ok(new
    {
        status = "ok",
        service = "DigitalPainting.Api",
        utc = DateTime.UtcNow
    });

    [HttpGet("ready")]
    public async Task<IActionResult> Ready([FromQuery] bool deep = false)
    {
        var checks = new List<object>();
        var failures = new List<string>();

        try
        {
            if (!await _db.Database.CanConnectAsync())
                throw new InvalidOperationException("数据库不可连接");
            _ = await _db.Users.CountAsync();
            _ = await _db.Courses.CountAsync();
            checks.Add(new { name = "database", status = "ok" });
        }
        catch (Exception ex)
        {
            checks.Add(new { name = "database", status = "failed", message = ex.GetType().Name });
            failures.Add("database");
        }

        try
        {
            var storage = Path.Combine(_env.ContentRootPath, "Storage");
            Directory.CreateDirectory(storage);
            var probe = Path.Combine(storage, $".ready_{Guid.NewGuid():N}.tmp");
            await System.IO.File.WriteAllTextAsync(probe, "ready");
            System.IO.File.Delete(probe);
            checks.Add(new { name = "storage", status = "ok" });
        }
        catch (Exception ex)
        {
            checks.Add(new { name = "storage", status = "failed", message = ex.GetType().Name });
            failures.Add("storage");
        }

        try
        {
            var token = _jwt.GenerateToken(new SysUser
            {
                Id = 0,
                Username = "health-probe",
                DisplayName = "健康检查",
                Role = "student"
            });
            var handler = new JwtSecurityTokenHandler();
            handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "DigitalPaintingPlatform",
                ValidAudience = "DigitalPaintingUsers",
                IssuerSigningKey = _jwt.GetKey()
            }, out _);
            checks.Add(new { name = "auth", status = "ok" });
        }
        catch (Exception ex)
        {
            checks.Add(new { name = "auth", status = "failed", message = ex.GetType().Name });
            failures.Add("auth");
        }

        if (deep)
        {
            try
            {
                var firstFile = await _db.ResourceFiles.OrderBy(f => f.Id).FirstOrDefaultAsync();
                if (firstFile == null)
                {
                    checks.Add(new { name = "resource", status = "skipped", message = "暂无课程资源" });
                }
                else
                {
                    var fullPath = Path.Combine(_env.ContentRootPath, "Storage", firstFile.StoragePath);
                    if (!System.IO.File.Exists(fullPath))
                        throw new FileNotFoundException("首个课程资源文件不存在");
                    checks.Add(new { name = "resource", status = "ok", fileId = firstFile.Id });
                }
            }
            catch (Exception ex)
            {
                checks.Add(new { name = "resource", status = "failed", message = ex.GetType().Name });
                failures.Add("resource");
            }
        }

        var payload = new
        {
            status = failures.Count == 0 ? "ready" : "not_ready",
            checks,
            failures,
            utc = DateTime.UtcNow
        };

        return failures.Count == 0
            ? Ok(payload)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, payload);
    }
}
