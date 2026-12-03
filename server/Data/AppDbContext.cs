using DigitalPainting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalPainting.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<SysDepartment> Departments => Set<SysDepartment>();
    public DbSet<SysUser> Users => Set<SysUser>();
    public DbSet<SysNotice> Notices => Set<SysNotice>();
    public DbSet<SysAttendance> Attendances => Set<SysAttendance>();
    public DbSet<EduCourse> Courses => Set<EduCourse>();
    public DbSet<EduCoursePlan> CoursePlans => Set<EduCoursePlan>();
    public DbSet<EduChapterTask> ChapterTasks => Set<EduChapterTask>();
    public DbSet<EduResourceFile> ResourceFiles => Set<EduResourceFile>();
    public DbSet<EduCourseMember> CourseMembers => Set<EduCourseMember>();
    public DbSet<EduStudentActivity> StudentActivities => Set<EduStudentActivity>();
    public DbSet<EduStudyHeartbeat> StudyHeartbeats => Set<EduStudyHeartbeat>();
    public DbSet<EduTaskNote> TaskNotes => Set<EduTaskNote>();
    public DbSet<EduTaskQuestion> TaskQuestions => Set<EduTaskQuestion>();
    public DbSet<EduGroup> Groups => Set<EduGroup>();
    public DbSet<EduGroupMember> GroupMembers => Set<EduGroupMember>();
    public DbSet<EduGroupTopic> GroupTopics => Set<EduGroupTopic>();
    public DbSet<EduGroupTopicReply> GroupTopicReplies => Set<EduGroupTopicReply>();
    public DbSet<EduGroupTopicFavorite> GroupTopicFavorites => Set<EduGroupTopicFavorite>();
    public DbSet<EduQuestion> Questions => Set<EduQuestion>();
    public DbSet<EduExam> Exams => Set<EduExam>();
    public DbSet<EduExamRecord> ExamRecords => Set<EduExamRecord>();
    public DbSet<EduHomework> Homeworks => Set<EduHomework>();
    public DbSet<EduFeedbackAppointment> FeedbackAppointments => Set<EduFeedbackAppointment>();
    public DbSet<EduStudentEvaluation> StudentEvaluations => Set<EduStudentEvaluation>();
    public DbSet<EduEvaluationWeightConfig> EvaluationWeightConfigs => Set<EduEvaluationWeightConfig>();
    public DbSet<StatDailyMetric> DailyMetrics => Set<StatDailyMetric>();
    public DbSet<HardwareDeviceSim> HardwareDevices => Set<HardwareDeviceSim>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SysUser>().HasIndex(u => u.Username).IsUnique();
        modelBuilder.Entity<SysUser>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<EduCourse>().HasIndex(c => c.Code).IsUnique();
        modelBuilder.Entity<StatDailyMetric>().HasIndex(s => s.StatDate).IsUnique();
        modelBuilder.Entity<EduCourseMember>().HasIndex(m => new { m.CourseId, m.UserId }).IsUnique();
        modelBuilder.Entity<EduStudyHeartbeat>().HasIndex(h => h.UserId);
        modelBuilder.Entity<EduExamRecord>().HasIndex(r => new { r.ExamId, r.UserId }).IsUnique();
        modelBuilder.Entity<EduStudentEvaluation>().HasIndex(e => e.UserId).IsUnique();
    }
}
