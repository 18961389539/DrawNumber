using System.Text;
using DigitalPainting.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PortalController : ControllerBase
{
    private readonly AppDbContext _db;
    public PortalController(AppDbContext db) => _db = db;

    [HttpGet("home")]
    public async Task<IActionResult> Home()
    {
        var courses = await _db.Courses
            .Where(c => c.IsPublished)
            .OrderBy(c => c.Code)
            .ToListAsync();

        var teachers = await _db.Users
            .Where(u => u.Role == "teacher" || u.Role == "admin")
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        var resourceCounts = await _db.ResourceFiles
            .Where(r => r.FileCategory == "project_pack")
            .GroupBy(r => r.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var notices = await _db.Notices
            .Where(n => n.IsPublished)
            .OrderByDescending(n => n.CreatedAt)
            .Take(5)
            .ToListAsync();

        var activities = await _db.StudentActivities
            .OrderByDescending(a => a.CreatedAt)
            .Take(10)
            .ToListAsync();

        var publishedCourseIds = courses.Select(c => c.Id).ToList();
        var recentWorks = await _db.Homeworks
            .Where(h => h.Status == "graded"
                && h.PreviewImageUrl != ""
                && publishedCourseIds.Contains(h.CourseId))
            .OrderByDescending(h => h.GradedAt ?? h.SubmittedAt)
            .Take(6)
            .ToListAsync();
        var workUserIds = recentWorks.Select(w => w.UserId).Distinct().ToList();
        var workUsers = await _db.Users
            .Where(u => workUserIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var courseTitles = courses.ToDictionary(c => c.Id, c => c.Title);

        var totalResources = await _db.ResourceFiles.CountAsync(r => r.FileCategory == "project_pack");
        var totalStudents = await _db.Users.CountAsync(u => u.Role == "student");
        var totalHours = courses.Sum(c => c.RequiredHours);

        return Ok(new
        {
            summary = new
            {
                courseCount = courses.Count,
                resourcePackCount = totalResources,
                studentCount = totalStudents,
                totalHours
            },
            courses = courses.Select(c => new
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
                teacherName = teachers.GetValueOrDefault(c.TeacherId, "实训导师"),
                projectPackCount = resourceCounts.GetValueOrDefault(c.Id, 0)
            }),
            notices,
            activities,
            recentWorks = recentWorks.Select(w => new
            {
                w.Id,
                w.Title,
                w.SubmissionType,
                w.PreviewImageUrl,
                studentName = workUsers.GetValueOrDefault(w.UserId, "学员"),
                courseTitle = courseTitles.GetValueOrDefault(w.CourseId, "实训课程"),
                w.GradedAt
            })
        });
    }

    [HttpGet("course-cover/{code}")]
    public IActionResult CourseCover(string code)
    {
        var palettes = new Dictionary<string, (string c1, string c2, string tag, string motif)>
        {
            ["C-01"] = ("#1d4ed8", "#06b6d4", "AIGC 基础课程", "<circle cx='490' cy='140' r='52' fill='none' stroke='rgba(255,255,255,0.35)' stroke-width='3'/><circle cx='565' cy='210' r='28' fill='rgba(255,255,255,0.18)'/><line x1='490' y1='140' x2='565' y2='210' stroke='rgba(255,255,255,0.45)' stroke-width='2'/>"),
            ["C-02"] = ("#6d28d9", "#db2777", "StableDiffusion 综合应用", "<rect x='420' y='80' width='80' height='44' rx='8' fill='rgba(255,255,255,0.16)' stroke='rgba(255,255,255,0.4)'/><rect x='525' y='150' width='80' height='44' rx='8' fill='rgba(255,255,255,0.16)' stroke='rgba(255,255,255,0.4)'/><path d='M500 102 C515 102, 510 172, 525 172' fill='none' stroke='rgba(255,255,255,0.6)' stroke-width='2.5'/>"),
            ["C-03"] = ("#0e7490", "#16a34a", "AI 生成图像课程", "<rect x='440' y='78' width='140' height='100' rx='10' fill='rgba(255,255,255,0.12)' stroke='rgba(255,255,255,0.38)'/><polygon points='455,165 495,112 530,145 552,125 570,165' fill='rgba(255,255,255,0.28)'/>"),
            ["C-04"] = ("#be185d", "#ea580c", "AI 生成视频课程", "<rect x='430' y='82' width='155' height='96' rx='12' fill='rgba(255,255,255,0.14)' stroke='rgba(255,255,255,0.38)'/><polygon points='495,108 538,130 495,152' fill='rgba(255,255,255,0.72)'/>"),
            ["C-05"] = ("#0369a1", "#38bdf8", "数字绘画软件基础", "<path d='M420 185 Q475 75 535 155 T600 95' fill='none' stroke='rgba(255,255,255,0.55)' stroke-width='7' stroke-linecap='round'/><circle cx='535' cy='155' r='8' fill='#fff'/>"),
            ["C-06"] = ("#c2410c", "#eab308", "ZBrush 3D 数字雕刻", "<circle cx='510' cy='140' r='68' fill='rgba(255,255,255,0.12)' stroke='rgba(255,255,255,0.4)' stroke-width='2'/><ellipse cx='510' cy='140' rx='68' ry='26' fill='none' stroke='rgba(255,255,255,0.32)'/><ellipse cx='510' cy='140' rx='26' ry='68' fill='none' stroke='rgba(255,255,255,0.32)'/>"),
            ["C-07"] = ("#4338ca", "#9333ea", "角色设计基础课程", "<circle cx='515' cy='96' r='24' fill='rgba(255,255,255,0.25)'/><path d='M478 190 L495 130 L535 130 L552 190 Z' fill='rgba(255,255,255,0.18)' stroke='rgba(255,255,255,0.42)'/>"),
            ["C-08"] = ("#047857", "#10b981", "场景绘画课程", "<line x1='410' y1='195' x2='520' y2='105' stroke='rgba(255,255,255,0.35)'/><line x1='610' y1='195' x2='520' y2='105' stroke='rgba(255,255,255,0.35)'/><line x1='410' y1='145' x2='610' y2='145' stroke='rgba(255,255,255,0.4)' stroke-dasharray='6 4'/>"),
            ["C-09"] = ("#9f1239", "#f43f5e", "PBR 次世代角色 · 演示2课时", "<polygon points='515,72 575,112 555,184 475,184 455,112' fill='rgba(255,255,255,0.15)' stroke='rgba(255,255,255,0.55)' stroke-width='2.5'/><circle cx='515' cy='130' r='22' fill='rgba(255,255,255,0.28)'/>"),
            ["C-10"] = ("#475569", "#94a3b8", "草稿课程", "<rect x='460' y='95' width='90' height='75' rx='8' fill='none' stroke='rgba(255,255,255,0.4)' stroke-dasharray='5 5'/>")
        };
        var (c1, c2, tag, motif) = palettes.GetValueOrDefault(code, ("#3b82f6", "#8b5cf6", code, ""));
        var svg = $@"<svg xmlns='http://www.w3.org/2000/svg' width='640' height='360' viewBox='0 0 640 360'>
  <defs>
    <linearGradient id='bg' x1='0' y1='0' x2='1' y2='1'>
      <stop offset='0%' stop-color='{c1}'/>
      <stop offset='100%' stop-color='{c2}'/>
    </linearGradient>
  </defs>
  <rect width='640' height='360' fill='url(#bg)' rx='16'/>
  <g>{motif}</g>
  <rect x='32' y='32' width='122' height='32' rx='16' fill='rgba(0,0,0,0.38)'/>
  <text x='93' y='53' text-anchor='middle' fill='#fff' font-family='Microsoft YaHei,sans-serif' font-size='14' font-weight='bold'>{System.Security.SecurityElement.Escape(code)} · 1080P</text>
  <text x='32' y='218' fill='#fff' font-family='Microsoft YaHei,sans-serif' font-size='30' font-weight='bold'>{System.Security.SecurityElement.Escape(tag)}</text>
  <text x='32' y='260' fill='rgba(255,255,255,0.88)' font-family='Microsoft YaHei,sans-serif' font-size='15'>XP-Pen Deco Pro MW Gen2 实训适配 · 含 4 套工程文件</text>
</svg>";
        return Content(svg, "image/svg+xml", Encoding.UTF8);
    }
}
