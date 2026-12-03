using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DigitalPainting.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class ExamRulesTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public ExamRulesTests(CustomWebAppFactory factory) => _factory = factory;

    private static async Task<string> LoginAsAsync(HttpClient client, string account, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { account, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    private static async Task<int> FindAvailableExamIdAsync(HttpClient client)
    {
        var myExams = await client.GetFromJsonAsync<JsonElement>("/api/exams/my");
        foreach (var exam in myExams.EnumerateArray())
        {
            if (exam.GetProperty("status").GetString() == "unsubmitted"
                && exam.GetProperty("canStart").GetBoolean())
            {
                return exam.GetProperty("examId").GetInt32();
            }
        }
        throw new InvalidOperationException("没有可用于测试的已发布考试");
    }

    [Fact]
    public async Task Exam_Start_Uses_Server_Time_And_Repeated_Submit_Is_Rejected()
    {
        var client = _factory.CreateClient();
        // 模拟移动端浏览器提交，确认接口规则不依赖桌面端。
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) Mobile Safari");
        var token = await LoginAsAsync(client, "student2", "Student123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var examId = await FindAvailableExamIdAsync(client);

        var before = await client.GetFromJsonAsync<JsonElement>($"/api/exams/{examId}/paper");
        Assert.True(before.GetProperty("notStarted").GetBoolean());
        Assert.Equal(0, before.GetProperty("questions").GetArrayLength());

        var startResp = await client.PostAsync($"/api/exams/{examId}/start", null);
        startResp.EnsureSuccessStatusCode();
        var start = await startResp.Content.ReadFromJsonAsync<JsonElement>();
        var startedAt = start.GetProperty("startedAt").GetString();
        Assert.False(string.IsNullOrWhiteSpace(startedAt));
        Assert.True(start.GetProperty("remainingSeconds").GetInt32() > 0);

        await Task.Delay(1100);

        var startAgainResp = await client.PostAsync($"/api/exams/{examId}/start", null);
        startAgainResp.EnsureSuccessStatusCode();
        var startAgain = await startAgainResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(startedAt, startAgain.GetProperty("startedAt").GetString());
        Assert.True(startAgain.GetProperty("remainingSeconds").GetInt32()
                    < start.GetProperty("remainingSeconds").GetInt32());

        var paper = await client.GetFromJsonAsync<JsonElement>($"/api/exams/{examId}/paper");
        Assert.False(paper.GetProperty("notStarted").GetBoolean());
        Assert.True(paper.GetProperty("questions").GetArrayLength() > 0);
        Assert.True(paper.GetProperty("remainingSeconds").GetInt32()
                    <= startAgain.GetProperty("remainingSeconds").GetInt32());

        var submit = await client.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        });
        submit.EnsureSuccessStatusCode();
        var submitted = await submit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual("unsubmitted", submitted.GetProperty("status").GetString());

        var duplicate = await client.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // 学生不能访问教师端的全量阅卷接口。
        var forbidden = await client.GetAsync("/api/exams/records/all");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Exam_Submit_After_Deadline_Is_Rejected_And_Paper_Is_Readonly()
    {
        var client = _factory.CreateClient();
        var token = await LoginAsAsync(client, "student3", "Student123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var examId = await FindAvailableExamIdAsync(client);
        (await client.PostAsync($"/api/exams/{examId}/start", null)).EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var student = await db.Users.FirstAsync(u => u.Username == "student3");
            var record = await db.ExamRecords.FirstAsync(r => r.ExamId == examId && r.UserId == student.Id);
            record.StartedAt = DateTime.UtcNow.AddMinutes(-60);
            record.DeadlineAt = DateTime.UtcNow.AddMinutes(-10);
            await db.SaveChangesAsync();
        }

        var paper = await client.GetFromJsonAsync<JsonElement>($"/api/exams/{examId}/paper");
        Assert.True(paper.GetProperty("expired").GetBoolean());
        Assert.Equal(0, paper.GetProperty("remainingSeconds").GetInt32());

        var late = await client.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        // 截止后 60 秒宽限内仍可交卷，但会标记为迟到交卷。
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var student = await db.Users.FirstAsync(u => u.Username == "student3");
            var record = await db.ExamRecords.FirstAsync(r => r.ExamId == examId && r.UserId == student.Id);
            record.DeadlineAt = DateTime.UtcNow.AddSeconds(-30);
            await db.SaveChangesAsync();
        }

        var withinGrace = await client.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        });
        withinGrace.EnsureSuccessStatusCode();
        var submitted = await withinGrace.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(submitted.GetProperty("submittedLate").GetBoolean());
    }

    [Fact]
    public async Task Exam_Open_Window_Is_Enforced()
    {
        int examId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var question = await db.Questions.OrderBy(q => q.Id).FirstAsync();
            var teacher = await db.Users.FirstAsync(u => u.Username == "teacher1");
            var exam = new DigitalPainting.Api.Models.EduExam
            {
                CourseId = question.CourseId,
                Title = "开考窗口回归测试",
                ExamCategory = "专项考试",
                DurationMinutes = 30,
                TotalScore = 100,
                QuestionIdsJson = JsonSerializer.Serialize(new[] { question.Id }),
                OpenStartAt = DateTime.UtcNow.AddDays(1),
                OpenEndAt = DateTime.UtcNow.AddDays(2),
                IsPublished = true,
                CreatedBy = teacher.Id
            };
            db.Exams.Add(exam);
            await db.SaveChangesAsync();
            examId = exam.Id;
        }

        var client = _factory.CreateClient();
        var token = await LoginAsAsync(client, "student5", "Student123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var paper = await client.GetFromJsonAsync<JsonElement>($"/api/exams/{examId}/paper");
        Assert.True(paper.GetProperty("notStarted").GetBoolean());
        Assert.False(paper.GetProperty("canStart").GetBoolean());

        var start = await client.PostAsync($"/api/exams/{examId}/start", null);
        Assert.Equal(HttpStatusCode.BadRequest, start.StatusCode);
    }

    [Fact]
    public async Task Teacher_Can_Reset_A_Submitted_Exam_For_Retake()
    {
        var student = _factory.CreateClient();
        var studentToken = await LoginAsAsync(student, "student4", "Student123!");
        student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);

        var examId = await FindAvailableExamIdAsync(student);
        (await student.PostAsync($"/api/exams/{examId}/start", null)).EnsureSuccessStatusCode();
        (await student.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        })).EnsureSuccessStatusCode();

        string ownerUsername;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var exam = await db.Exams.FindAsync(examId);
            var course = await db.Courses.FindAsync(exam!.CourseId);
            var owner = await db.Users.FindAsync(course!.TeacherId);
            ownerUsername = owner!.Username;
        }

        var teacher = _factory.CreateClient();
        var teacherToken = await LoginAsAsync(teacher, ownerUsername, "Teacher123!");
        teacher.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);

        var records = await teacher.GetFromJsonAsync<JsonElement>("/api/exams/records/all");
        var record = records.EnumerateArray().First(r =>
            r.GetProperty("examId").GetInt32() == examId
            && r.GetProperty("studentName").GetString() == "赵若曦");
        var recordId = record.GetProperty("id").GetInt32();

        var reset = await teacher.PostAsJsonAsync($"/api/exams/records/{recordId}/reset", new { });
        reset.EnsureSuccessStatusCode();

        var myExams = await student.GetFromJsonAsync<JsonElement>("/api/exams/my");
        var mine = myExams.EnumerateArray().First(e => e.GetProperty("examId").GetInt32() == examId);
        Assert.Equal("unsubmitted", mine.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("startedAt").ValueKind);

        // 重置后旧客户端再交卷，不能把答卷写回已重置的记录。
        var staleSubmit = await student.PostAsJsonAsync($"/api/exams/{examId}/submit", new
        {
            answers = new Dictionary<string, string>()
        });
        Assert.Equal(HttpStatusCode.BadRequest, staleSubmit.StatusCode);

        var restart = await student.PostAsync($"/api/exams/{examId}/start", null);
        restart.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Teacher_Reset_After_Window_Requires_Retake_Window()
    {
        int examId;
        int recordId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var question = await db.Questions.OrderBy(q => q.Id).FirstAsync();
            var teacher = await db.Users.FirstAsync(u => u.Username == "teacher1");
            var student = await db.Users.FirstAsync(u => u.Username == "student5");

            var exam = new DigitalPainting.Api.Models.EduExam
            {
                CourseId = question.CourseId,
                Title = "已关闭考试补考回归",
                ExamCategory = "专项考试",
                DurationMinutes = 30,
                TotalScore = 100,
                QuestionIdsJson = JsonSerializer.Serialize(new[] { question.Id }),
                OpenStartAt = DateTime.UtcNow.AddDays(-2),
                OpenEndAt = DateTime.UtcNow.AddDays(-1),
                IsPublished = true,
                CreatedBy = teacher.Id
            };
            db.Exams.Add(exam);
            await db.SaveChangesAsync();

            var record = new DigitalPainting.Api.Models.EduExamRecord
            {
                ExamId = exam.Id,
                UserId = student.Id,
                Status = "graded",
                AnswersJson = "{}",
                ObjectiveScore = 80,
                TotalScore = 80,
                SubmittedAt = DateTime.UtcNow.AddDays(-2),
                GradedAt = DateTime.UtcNow.AddDays(-2),
                GradedBy = teacher.Id
            };
            db.ExamRecords.Add(record);
            await db.SaveChangesAsync();
            examId = exam.Id;
            recordId = record.Id;
        }

        var teacherClient = _factory.CreateClient();
        var teacherToken = await LoginAsAsync(teacherClient, "teacher1", "Teacher123!");
        teacherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);

        var withoutWindow = await teacherClient.PostAsJsonAsync($"/api/exams/records/{recordId}/reset", new { });
        Assert.Equal(HttpStatusCode.Conflict, withoutWindow.StatusCode);

        var withWindow = await teacherClient.PostAsJsonAsync($"/api/exams/records/{recordId}/reset", new
        {
            retakeOpenUntil = DateTime.UtcNow.AddDays(1)
        });
        withWindow.EnsureSuccessStatusCode();

        var studentClient = _factory.CreateClient();
        var studentToken = await LoginAsAsync(studentClient, "student5", "Student123!");
        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);

        var myExams = await studentClient.GetFromJsonAsync<JsonElement>("/api/exams/my");
        var mine = myExams.EnumerateArray().First(e => e.GetProperty("examId").GetInt32() == examId);
        Assert.Equal("unsubmitted", mine.GetProperty("status").GetString());
        Assert.True(mine.GetProperty("canStart").GetBoolean());

        var start = await studentClient.PostAsync($"/api/exams/{examId}/start", null);
        start.EnsureSuccessStatusCode();
        var started = await start.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(started.GetProperty("remainingSeconds").GetInt32() > 0);
    }

    [Fact]
    public async Task Resource_Download_Checks_Enrollment_Publication_And_Teacher_Ownership()
    {
        int courseId;
        int fileId;
        int taskId;
        int student5Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var source = await db.ResourceFiles.OrderBy(f => f.Id).FirstAsync();
            var teacher1 = await db.Users.FirstAsync(u => u.Username == "teacher1");
            var student5 = await db.Users.FirstAsync(u => u.Username == "student5");
            student5Id = student5.Id;

            var course = new DigitalPainting.Api.Models.EduCourse
            {
                Code = $"TEST-DL-{Guid.NewGuid():N}",
                Title = "下载权限回归课程",
                Category = "测试",
                CourseType = "录播实训课",
                TeachingPlanName = "下载权限回归",
                TeacherId = teacher1.Id,
                IsPublished = true
            };
            db.Courses.Add(course);
            await db.SaveChangesAsync();

            var file = new DigitalPainting.Api.Models.EduResourceFile
            {
                CourseId = course.Id,
                PackCode = "TEST-DL",
                Title = "下载权限回归资料",
                FileName = source.FileName,
                FileFormat = source.FileFormat,
                SoftwareVersion = "测试",
                FileSizeBytes = source.FileSizeBytes,
                Sha256Hash = source.Sha256Hash,
                StoragePath = source.StoragePath,
                AcceptanceStatus = "模拟资源",
                UploadedBy = teacher1.Id
            };
            db.ResourceFiles.Add(file);

            var task = new DigitalPainting.Api.Models.EduChapterTask
            {
                CourseId = course.Id,
                ChapterIndex = 1,
                ChapterTitle = "下载权限回归章节",
                SectionTitle = "下载权限回归小节",
                TaskTitle = "下载权限回归任务",
                TaskType = "video",
                DurationSeconds = 60,
                SortOrder = 1
            };
            db.ChapterTasks.Add(task);
            await db.SaveChangesAsync();
            courseId = course.Id;
            fileId = file.Id;
            taskId = task.Id;
        }

        async Task<HttpClient> LoginClientAsync(string account, string password)
        {
            var client = _factory.CreateClient();
            var token = await LoginAsAsync(client, account, password);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        var student = await LoginClientAsync("student5", "Student123!");
        var notEnrolled = await student.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, notEnrolled.StatusCode);

        // 未选课允许观看和做任务，但不能因此获得下载权限。
        var heartbeat = await student.PostAsJsonAsync("/api/learning/heartbeat", new
        {
            courseId,
            taskId,
            deltaSeconds = 60,
            lastPositionSeconds = 60,
            markCompleted = true,
            deviceType = "mobile"
        });
        heartbeat.EnsureSuccessStatusCode();

        var learningOnly = await student.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, learningOnly.StatusCode);

        var myCourses = await student.GetFromJsonAsync<JsonElement>("/api/learning/my-courses");
        var learningCourse = myCourses.EnumerateArray().First(c => c.GetProperty("id").GetInt32() == courseId);
        Assert.False(learningCourse.GetProperty("isEnrolled").GetBoolean());

        var favorite = await student.PostAsync($"/api/courses/{courseId}/favorite", null);
        favorite.EnsureSuccessStatusCode();

        // 仅收藏不等于选课，仍不能下载。
        var favoriteOnly = await student.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, favoriteOnly.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var member = await db.CourseMembers.FirstAsync(m => m.CourseId == courseId && m.UserId == student5Id);
            Assert.False(member.IsEnrolled);
            Assert.True(member.IsFavorite);
            Assert.True(member.ProgressPercent > 0);
        }

        var enroll = await student.PostAsync($"/api/courses/{courseId}/enroll", null);
        enroll.EnsureSuccessStatusCode();

        var enrolled = await student.GetAsync($"/api/courses/files/{fileId}/download");
        enrolled.EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var course = await db.Courses.FindAsync(courseId);
            course!.IsPublished = false;
            await db.SaveChangesAsync();
        }

        var unpublished = await student.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, unpublished.StatusCode);

        var ownerTeacher = await LoginClientAsync("teacher1", "Teacher123!");
        (await ownerTeacher.GetAsync($"/api/courses/files/{fileId}/download")).EnsureSuccessStatusCode();

        var otherTeacher = await LoginClientAsync("teacher2", "Teacher123!");
        var otherTeacherDenied = await otherTeacher.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, otherTeacherDenied.StatusCode);

        var admin = await LoginClientAsync("admin", "Admin123!");
        (await admin.GetAsync($"/api/courses/files/{fileId}/download")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Teacher_Can_Mark_Resource_Acceptance_Status()
    {
        int courseId;
        int fileId;
        string ownerUsername;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var file = await db.ResourceFiles.OrderBy(f => f.Id).FirstAsync();
            courseId = file.CourseId;
            fileId = file.Id;
            var course = await db.Courses.FindAsync(courseId);
            var owner = await db.Users.FindAsync(course!.TeacherId);
            ownerUsername = owner!.Username;
        }

        var teacher = _factory.CreateClient();
        var token = await LoginAsAsync(teacher, ownerUsername, "Teacher123!");
        teacher.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var update = await teacher.PutAsJsonAsync($"/api/courses/{courseId}/files/{fileId}/acceptance", new
        {
            acceptanceStatus = "已验收"
        });
        update.EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var file = await db.ResourceFiles.FindAsync(fileId);
            Assert.Equal("已验收", file!.AcceptanceStatus);
        }

        var student = _factory.CreateClient();
        var studentToken = await LoginAsAsync(student, "student1", "Student123!");
        student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var forbidden = await student.PutAsJsonAsync($"/api/courses/{courseId}/files/{fileId}/acceptance", new
        {
            acceptanceStatus = "已验收"
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Resource_Download_Requires_Authentication()
    {
        int fileId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            fileId = await db.ResourceFiles.OrderBy(f => f.Id).Select(f => f.Id).FirstAsync();
        }

        var anonymous = _factory.CreateClient();
        var denied = await anonymous.GetAsync($"/api/courses/files/{fileId}/download");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var student = _factory.CreateClient();
        var token = await LoginAsAsync(student, "student1", "Student123!");
        student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var allowed = await student.GetAsync($"/api/courses/files/{fileId}/download");
        allowed.EnsureSuccessStatusCode();
    }
}
