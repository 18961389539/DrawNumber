using System.ComponentModel.DataAnnotations;

namespace DigitalPainting.Api.Models;

public class SysDepartment
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(50)] public string Code { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SysUser
{
    public int Id { get; set; }
    [MaxLength(80)] public string Username { get; set; } = "";
    [MaxLength(120)] public string Email { get; set; } = "";
    [MaxLength(200)] public string PasswordHash { get; set; } = "";
    [MaxLength(80)] public string DisplayName { get; set; } = "";
    [MaxLength(20)] public string Role { get; set; } = "student"; // admin, teacher, student
    [MaxLength(40)] public string StudentPermission { get; set; } = "标准实训权限";
    public int DepartmentId { get; set; } = 1;
    [MaxLength(300)] public string AvatarUrl { get; set; } = "";
    [MaxLength(500)] public string Bio { get; set; } = "";
    public bool IsOnline { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SysNotice
{
    public int Id { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    [MaxLength(30)] public string NoticeType { get; set; } = "upgrade"; // upgrade, announcement
    public bool IsPublished { get; set; } = true;
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SysAttendance
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CourseId { get; set; }
    [MaxLength(20)] public string AttendDate { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "present"; // present, late, absent
    public int DurationMinutes { get; set; } = 45;
}

public class EduCourse
{
    public int Id { get; set; }
    [MaxLength(30)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(80)] public string Category { get; set; } = "数字绘画实训";
    [MaxLength(40)] public string CourseType { get; set; } = "录播实训课"; // 录播实训课, 线下课程, 培训项目, 直播活动
    [MaxLength(150)] public string TeachingPlanName { get; set; } = "";
    public string Description { get; set; } = "";
    [MaxLength(300)] public string CoverUrl { get; set; } = "";
    public double RequiredHours { get; set; }
    public bool IsPublished { get; set; } = true;
    public int TeacherId { get; set; }
    public DateTime OpenStartAt { get; set; } = DateTime.UtcNow.AddDays(-30);
    public DateTime OpenEndAt { get; set; } = DateTime.UtcNow.AddDays(180);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduCoursePlan
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    [MaxLength(150)] public string PlanName { get; set; } = "";
    [MaxLength(300)] public string QrTargetPath { get; set; } = "";
    public int TrainingProjectCount { get; set; } = 1;
    public int OfflineClassCount { get; set; } = 1;
}

public class EduChapterTask
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int ChapterIndex { get; set; }
    [MaxLength(150)] public string ChapterTitle { get; set; } = "";
    [MaxLength(150)] public string SectionTitle { get; set; } = "";
    [MaxLength(200)] public string TaskTitle { get; set; } = "";
    [MaxLength(30)] public string TaskType { get; set; } = "video"; // video, audio, article, homework, exam, live
    [MaxLength(300)] public string MediaUrl { get; set; } = "";
    public int DurationSeconds { get; set; } = 1800;
    [MaxLength(20)] public string Resolution { get; set; } = "1080P";
    public bool IsDemoLesson { get; set; }
    [MaxLength(30)] public string LiveStatus { get; set; } = ""; // "", 未开始, 直播中, 已结束
    public string ArticleContent { get; set; } = "";
    public int SortOrder { get; set; }
}

public class EduResourceFile
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    [MaxLength(40)] public string PackCode { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(40)] public string FileCategory { get; set; } = "project_pack"; // courseware, project_pack, document, video
    [MaxLength(200)] public string FileName { get; set; } = "";
    [MaxLength(30)] public string FileFormat { get; set; } = ".zip";
    [MaxLength(80)] public string SoftwareVersion { get; set; } = "";
    public long FileSizeBytes { get; set; }
    [MaxLength(128)] public string Sha256Hash { get; set; } = "";
    [MaxLength(400)] public string StoragePath { get; set; } = "";
    [MaxLength(20)] public string AcceptanceStatus { get; set; } = "待验收"; // 待验收, 模拟资源, 正式资源, 已验收
    public int UploadedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduCourseMember
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int UserId { get; set; }
    public bool IsEnrolled { get; set; } = true;
    public bool IsFavorite { get; set; }
    public double ProgressPercent { get; set; }
    public string CompletedTaskIdsJson { get; set; } = "[]";
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class EduStudentActivity
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int UserId { get; set; }
    [MaxLength(40)] public string ActionType { get; set; } = "start_study"; // join_course, start_study, favorite_course, complete_task
    [MaxLength(300)] public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduStudyHeartbeat
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CourseId { get; set; }
    public int TaskId { get; set; }
    public int DeltaSeconds { get; set; }
    public int LastPositionSeconds { get; set; }
    [MaxLength(20)] public string DeviceType { get; set; } = "pc"; // pc, ipad, mobile
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}

public class EduTaskNote
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int TaskId { get; set; }
    public int UserId { get; set; }
    public string Content { get; set; } = "";
    public bool IsSharedToClassmates { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class EduTaskQuestion
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int TaskId { get; set; }
    public int UserId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    [MaxLength(200)] public string CloudAttachmentName { get; set; } = "";
    [MaxLength(300)] public string CloudAttachmentUrl { get; set; } = "";
    public string ReplyContent { get; set; } = "";
    public int? RepliedBy { get; set; }
    public DateTime? RepliedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduGroup
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(400)] public string Description { get; set; } = "";
    public int CourseId { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduGroupMember
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int UserId { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}

public class EduGroupTopic
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int CourseId { get; set; }
    public int AuthorId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    [MaxLength(30)] public string TopicType { get; set; } = "话题"; // 话题, 问题
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduGroupTopicReply
{
    public int Id { get; set; }
    public int TopicId { get; set; }
    public int AuthorId { get; set; }
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduGroupTopicFavorite
{
    public int Id { get; set; }
    public int TopicId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduQuestion
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int? ChapterTaskId { get; set; }
    [MaxLength(30)] public string QuestionType { get; set; } = "single"; // single, multiple, judge, fill, essay
    public string Stem { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public string CorrectAnswer { get; set; } = "";
    public string Analysis { get; set; } = "";
    [MaxLength(20)] public string Difficulty { get; set; } = "中等";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduExam
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(40)] public string ExamCategory { get; set; } = "专项考试"; // 专项考试, 培训项目考试, 线下课程开班线上考试
    public int DurationMinutes { get; set; } = 60;
    public int TotalScore { get; set; } = 100;
    public string QuestionIdsJson { get; set; } = "[]";
    public DateTime OpenStartAt { get; set; } = DateTime.UtcNow.AddDays(-7);
    public DateTime OpenEndAt { get; set; } = DateTime.UtcNow.AddDays(90);
    public bool IsPublished { get; set; } = true;
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EduExamRecord
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int UserId { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "unsubmitted"; // unsubmitted(未交卷), ungraded(未批阅), graded(已批阅)
    public string AnswersJson { get; set; } = "{}";
    public double ObjectiveScore { get; set; }
    public double SubjectiveScore { get; set; }
    public double TotalScore { get; set; }
    public string TeacherComment { get; set; } = "";
    public DateTime? StartedAt { get; set; }
    public DateTime? DeadlineAt { get; set; }
    public DateTime? RetakeOpenUntil { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public bool SubmittedLate { get; set; }
    public DateTime? GradedAt { get; set; }
    public int? GradedBy { get; set; }
    public int ResetCount { get; set; }
    public DateTime? LastResetAt { get; set; }
    public int? ResetBy { get; set; }
}

public class EduHomework
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int TaskId { get; set; }
    public int UserId { get; set; }
    [MaxLength(30)] public string SubmissionType { get; set; } = "homework"; // homework, game_art, film_animation
    [MaxLength(200)] public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    [MaxLength(300)] public string FileName { get; set; } = "";
    [MaxLength(300)] public string FileUrl { get; set; } = "";
    [MaxLength(300)] public string PreviewImageUrl { get; set; } = "";
    public string AnnotationImageDataUrl { get; set; } = "";
    public string AnnotationNotesJson { get; set; } = "[]";
    public double? Score { get; set; }
    public string TeacherFeedback { get; set; } = "";
    [MaxLength(30)] public string Status { get; set; } = "pending"; // pending, graded, returned
    public int Version { get; set; } = 1;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? GradedAt { get; set; }
    public int? GradedBy { get; set; }
}

public class EduFeedbackAppointment
{
    public int Id { get; set; }
    public int HomeworkId { get; set; }
    public int CourseId { get; set; }
    public int StudentId { get; set; }
    public int? TeacherId { get; set; }
    [MaxLength(100)] public string PreferredTime { get; set; } = "";
    public string TopicNote { get; set; } = "";
    [MaxLength(30)] public string Status { get; set; } = "requested"; // requested, confirmed, completed
    public string FeedbackConclusion { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}

public class EduEvaluationWeightConfig
{
    public int Id { get; set; }
    public double Process { get; set; } = 20;
    public double Task { get; set; } = 20;
    public double Exam { get; set; } = 20;
    public double Homework { get; set; } = 30;
    public double Attendance { get; set; } = 10;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int? UpdatedBy { get; set; }
}

public class EduStudentEvaluation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public double ProcessScore { get; set; }
    public double TaskCompletionScore { get; set; }
    public double TheoryExamScore { get; set; }
    public double HomeworkScore { get; set; }
    public double AttendanceScore { get; set; }
    public double TotalScore { get; set; }
    [MaxLength(20)] public string GradeLevel { get; set; } = "良好";
    public string Suggestion { get; set; } = "";
    public string WeightsJson { get; set; } = "{\"process\":20,\"task\":20,\"exam\":20,\"homework\":30,\"attendance\":10}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class StatDailyMetric
{
    public int Id { get; set; }
    [MaxLength(20)] public string StatDate { get; set; } = ""; // yyyy-MM-dd
    public int LoginCount { get; set; }
    public int ActiveLearnerCount { get; set; }
    public int OnlineDurationMinutes { get; set; }
    public int TrainingCount { get; set; }
    public int ExamCount { get; set; }
    public int ActivityCount { get; set; }
}

public class HardwareDeviceSim
{
    public int Id { get; set; }
    public int KitIndex { get; set; } // 1..6
    [MaxLength(100)] public string DeviceName { get; set; } = "";
    [MaxLength(100)] public string Model { get; set; } = "XP-Pen Deco Pro MW Gen2";
    [MaxLength(20)] public string ActiveChannel { get; set; } = "bt1"; // bt1, bt2, usb
    public int PressureLevel { get; set; } = 8192;
    public int SamplingRateK { get; set; } = 32;
    public int ReportRateRps { get; set; } = 300;
    public int TiltRangeDeg { get; set; } = 60;
    [MaxLength(40)] public string ActiveAreaMm { get; set; } = "260 x 140";
    public int TabletCountPerKit { get; set; } = 11;
    public int PenCountPerKit { get; set; } = 11;
    public string ShortcutPresetJson { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
