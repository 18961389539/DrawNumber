using System.Security.Claims;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Services;

// 统一的服务端数据范围规则：管理员全局，教师仅本人授课课程，学生仅本人。
public class AccessScopeService
{
    private readonly AppDbContext _db;

    public AccessScopeService(AppDbContext db) => _db = db;

    public static int GetUserId(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<List<int>> GetTeacherCourseIdsAsync(int teacherId) =>
        await _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id).ToListAsync();

    public async Task<List<int>> GetTeacherStudentIdsAsync(int teacherId)
    {
        var courseIds = _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id);
        return await _db.CourseMembers
            .Where(m => courseIds.Contains(m.CourseId))
            .Select(m => m.UserId)
            .Distinct()
            .ToListAsync();
    }

    public async Task<bool> CanAccessStudentAsync(ClaimsPrincipal user, int studentId)
    {
        if (user.IsInRole("admin")) return true;
        if (user.IsInRole("student")) return GetUserId(user) == studentId;
        if (!user.IsInRole("teacher")) return false;

        var teacherId = GetUserId(user);
        var courseIds = _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id);
        return await _db.CourseMembers.AnyAsync(m => m.UserId == studentId && courseIds.Contains(m.CourseId));
    }

    public async Task<bool> CanManageCourseAsync(ClaimsPrincipal user, int courseId)
    {
        if (user.IsInRole("admin")) return true;
        if (!user.IsInRole("teacher")) return false;

        var teacherId = GetUserId(user);
        return await _db.Courses.AnyAsync(c => c.Id == courseId && c.TeacherId == teacherId);
    }

    public async Task<bool> CanReviewHomeworkAsync(ClaimsPrincipal user, EduHomework homework)
    {
        if (user.IsInRole("admin")) return true;
        if (!user.IsInRole("teacher")) return false;

        var teacherId = GetUserId(user);
        return await _db.Courses.AnyAsync(c => c.Id == homework.CourseId && c.TeacherId == teacherId);
    }

    public IQueryable<EduHomework> ApplyHomeworkScope(ClaimsPrincipal user, IQueryable<EduHomework> query)
    {
        if (user.IsInRole("admin")) return query;

        if (user.IsInRole("teacher"))
        {
            var teacherId = GetUserId(user);
            var courseIds = _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id);
            return query.Where(h => courseIds.Contains(h.CourseId));
        }

        var uid = GetUserId(user);
        return query.Where(h => h.UserId == uid);
    }

    public IQueryable<EduFeedbackAppointment> ApplyAppointmentScope(ClaimsPrincipal user, IQueryable<EduFeedbackAppointment> query)
    {
        if (user.IsInRole("admin")) return query;

        if (user.IsInRole("teacher"))
        {
            var teacherId = GetUserId(user);
            var courseIds = _db.Courses.Where(c => c.TeacherId == teacherId).Select(c => c.Id);
            return query.Where(a => courseIds.Contains(a.CourseId));
        }

        var uid = GetUserId(user);
        return query.Where(a => a.StudentId == uid);
    }
}
