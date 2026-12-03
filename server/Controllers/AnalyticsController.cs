using DigitalPainting.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "admin")]
public class AnalyticsController : ControllerBase
{
    private readonly AppDbContext _db;
    public AnalyticsController(AppDbContext db) => _db = db;

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard([FromQuery] string dimension = "this_week")
    {
        var userTotal = await _db.Users.CountAsync();
        var teacherTotal = await _db.Users.CountAsync(u => u.Role == "teacher");
        var onlineCourseCount = await _db.Courses.CountAsync(c => c.IsPublished && c.CourseType != "线下课程");
        var offlineCourseCount = await _db.Courses.CountAsync(c => c.IsPublished && c.CourseType == "线下课程");
        var trainingProjectCount = await _db.Courses.CountAsync(c => c.CourseType == "培训项目");
        var examTotal = await _db.Exams.CountAsync();
        var specialExamCount = await _db.Exams.CountAsync(e => e.ExamCategory == "专项考试");
        var trainingExamCount = await _db.Exams.CountAsync(e => e.ExamCategory == "培训项目考试");
        var offlineOnlineExamCount = await _db.Exams.CountAsync(e => e.ExamCategory == "线下课程开班线上考试");
        var activityTotal = await _db.StudentActivities.CountAsync() + await _db.ChapterTasks.CountAsync(t => t.TaskType == "live");

        // Trend by本周/上周/本月/上月
        var now = DateTime.UtcNow.Date;
        DateTime start;
        DateTime end = now;
        int diffToMonday = ((int)now.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var thisMonday = now.AddDays(-diffToMonday);

        switch (dimension)
        {
            case "last_week":
                start = thisMonday.AddDays(-7);
                end = thisMonday.AddDays(-1);
                break;
            case "this_month":
                start = new DateTime(now.Year, now.Month, 1);
                break;
            case "last_month":
                var firstThisMonth = new DateTime(now.Year, now.Month, 1);
                start = firstThisMonth.AddMonths(-1);
                end = firstThisMonth.AddDays(-1);
                break;
            default: // this_week
                start = thisMonday;
                break;
        }

        var sStr = start.ToString("yyyy-MM-dd");
        var eStr = end.ToString("yyyy-MM-dd");
        var trend = await _db.DailyMetrics
            .Where(m => string.Compare(m.StatDate, sStr) >= 0 && string.Compare(m.StatDate, eStr) <= 0)
            .OrderBy(m => m.StatDate)
            .ToListAsync();

        // Personal & Department duration rankings
        var students = await _db.Users.Where(u => u.Role == "student").ToListAsync();
        var depts = await _db.Departments.ToDictionaryAsync(d => d.Id, d => d.Name);

        // 聚合下推到数据库，避免心跳量增长后把全部明细加载进内存。
        var userSeconds = await _db.StudyHeartbeats
            .GroupBy(h => h.UserId)
            .Select(g => new { UserId = g.Key, Seconds = g.Sum(x => x.DeltaSeconds) })
            .ToDictionaryAsync(x => x.UserId, x => x.Seconds);
        var personalRanking = students.Select(s => new
        {
            userId = s.Id,
            name = s.DisplayName,
            departmentName = depts.GetValueOrDefault(s.DepartmentId, "数字媒体学院"),
            durationMinutes = Math.Round(userSeconds.GetValueOrDefault(s.Id, 0) / 60.0, 1)
        })
        .OrderByDescending(x => x.durationMinutes)
        .Take(10)
        .ToList();

        var deptRanking = students
            .GroupBy(s => s.DepartmentId)
            .Select(g => new
            {
                departmentId = g.Key,
                departmentName = depts.GetValueOrDefault(g.Key, "学院"),
                studentCount = g.Count(),
                totalDurationMinutes = Math.Round(g.Sum(s => userSeconds.GetValueOrDefault(s.Id, 0)) / 60.0, 1)
            })
            .OrderByDescending(x => x.totalDurationMinutes)
            .ToList();

        return Ok(new
        {
            kpis = new
            {
                userTotal,
                teacherTotal,
                courseTotal = onlineCourseCount + offlineCourseCount,
                onlineCourseCount,
                offlineCourseCount,
                trainingTotal = trainingProjectCount + offlineCourseCount,
                trainingProjectCount,
                offlineClassCount = offlineCourseCount,
                examTotal,
                specialExamCount,
                trainingExamCount,
                offlineOnlineExamCount,
                activityTotal
            },
            dimension,
            trend,
            personalRanking,
            deptRanking
        });
    }
}
