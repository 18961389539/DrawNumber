using System.Text.Json;
using DigitalPainting.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/hardware")]
public class HardwareSimController : ControllerBase
{
    private readonly AppDbContext _db;
    public HardwareSimController(AppDbContext db) => _db = db;

    public record UpdateDeviceReq(string ActiveChannel, object? ShortcutPreset);

    [HttpGet("devices")]
    public async Task<IActionResult> ListDevices()
    {
        var devices = await _db.HardwareDevices.OrderBy(d => d.KitIndex).ToListAsync();
        return Ok(devices);
    }

    [HttpPut("devices/{kitIndex:int}")]
    public async Task<IActionResult> UpdateDevice(int kitIndex, [FromBody] UpdateDeviceReq req)
    {
        var dev = await _db.HardwareDevices.FirstOrDefaultAsync(d => d.KitIndex == kitIndex);
        if (dev == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.ActiveChannel)) dev.ActiveChannel = req.ActiveChannel;
        if (req.ShortcutPreset != null) dev.ShortcutPresetJson = JsonSerializer.Serialize(req.ShortcutPreset);
        dev.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(dev);
    }

    [HttpGet("compliance")]
    public async Task<IActionResult> ComplianceInfo()
    {
        var courseCount = await _db.Courses.CountAsync(c => c.IsPublished);
        var packCount = await _db.ResourceFiles.CountAsync(r => r.FileCategory == "project_pack");
        var pbrDemos = await _db.ChapterTasks.CountAsync(t => t.IsDemoLesson && t.DurationSeconds >= 1800);

        return Ok(new
        {
            platformMetrics = new
            {
                publishedCourseCount = courseCount,
                projectPackCount = packCount,
                pbrDemoLessonsAtLeast30Min = pbrDemos,
                hardwareKitsCount = await _db.HardwareDevices.CountAsync()
            },
            copyrightCertificates = new[]
            {
                new { index = 1, scope = "教师端（[创建课程]、[试卷批阅]、[作业批改]）", certNo = "软著登字第2026SR018421号（模拟占位）", holder = "数字绘画实训教学软件 V2.6（模拟申报主体）", status = "已提供模拟登记预览，正式交付前须核验加盖公章原件" },
                new { index = 2, scope = "学生端（[我的课程]、小组讨论、[我的考试]）", certNo = "软著登字第2026SR018422号（模拟占位）", holder = "数字绘画在线学习与实训系统 V2.6（模拟申报主体）", status = "已提供模拟登记预览，正式交付前须核验加盖公章原件" },
                new { index = 3, scope = "录播专区学习界面（问答/笔记/作业与预约反馈）", certNo = "软著登字第2026SR018423号（模拟占位）", holder = "数字绘画录播实训与互动反馈系统 V2.6（模拟申报主体）", status = "已提供模拟登记预览，正式交付前须核验加盖公章原件" },
                new { index = 4, scope = "课程管理产品（在教课程/发布/资源/题库管理）", certNo = "软著登字第2026SR018424号（模拟占位）", holder = "数字媒体课程与题库管理系统 V2.6（模拟申报主体）", status = "已提供模拟登记预览，正式交付前须核验加盖公章原件" },
                new { index = 5, scope = "后台教务管理（学生导入/头像/密码重置）", certNo = "软著登字第2026SR018425号（模拟占位）", holder = "实训平台教务运维管理系统 V2.6（模拟申报主体）", status = "已提供模拟登记预览，正式交付前须核验加盖公章原件" }
            }
        });
    }
}
