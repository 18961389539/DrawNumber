using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class AccessScopeTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public AccessScopeTests(CustomWebAppFactory factory) => _factory = factory;

    private async Task<string> LoginAsAsync(HttpClient client, string account, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { account, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        var resp = await client.GetAsync(url);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string> CreateCourseAsync(HttpClient client, string title)
    {
        var resp = await client.PostAsJsonAsync("/api/courses", new
        {
            title,
            category = "数字绘画实训",
            courseType = "录播实训课",
            teachingPlanName = "权限隔离测试教学计划",
            description = "用于验证教师授课范围的数据隔离",
            requiredHours = 2.0
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("id").GetInt32().ToString();
    }

    private static async Task<JsonElement> AddStudentAsync(HttpClient adminClient, string prefix)
    {
        var email = $"{prefix}_{Guid.NewGuid():N}@school.edu.cn";
        var resp = await adminClient.PostAsJsonAsync("/api/admin/students", new
        {
            email,
            displayName = $"{prefix}测试生",
            password = "Student123!",
            confirmPassword = "Student123!",
            studentPermission = "标准实训权限",
            departmentId = 1
        });
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<int> GetFirstTaskIdAsync(HttpClient client, string courseId)
    {
        var detail = await GetJsonAsync(client, $"/api/courses/{courseId}");
        return detail.GetProperty("tasks")[0].GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Course_Based_Teacher_Scope_Is_Enforced_Across_Archives_And_Works()
    {
        var client = _factory.CreateClient();
        var adminToken = await LoginAsAsync(client, "admin", "Admin123!");
        var teacher1Token = await LoginAsAsync(client, "teacher1", "Teacher123!");
        var teacher2Token = await LoginAsAsync(client, "teacher2", "Teacher123!");

        // 1. 两名教师各建一门课程，两名新学生各自只加入其中一门。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var teacher1CourseId = await CreateCourseAsync(client, $"教师一隔离课程 {Guid.NewGuid():N}");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
        var teacher2CourseId = await CreateCourseAsync(client, $"教师二隔离课程 {Guid.NewGuid():N}");
        var teacher2TaskId = await GetFirstTaskIdAsync(client, teacher2CourseId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var studentA = await AddStudentAsync(client, "scope_a");
        var studentB = await AddStudentAsync(client, "scope_b");
        var studentAId = studentA.GetProperty("id").GetInt32();
        var studentBId = studentB.GetProperty("id").GetInt32();

        var studentAToken = await LoginAsAsync(client, studentA.GetProperty("username").GetString()!, "Student123!");
        var studentBToken = await LoginAsAsync(client, studentB.GetProperty("username").GetString()!, "Student123!");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAToken);
        (await client.PostAsync($"/api/courses/{teacher2CourseId}/enroll", null)).EnsureSuccessStatusCode();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentBToken);
        (await client.PostAsync($"/api/courses/{teacher1CourseId}/enroll", null)).EnsureSuccessStatusCode();

        // 2. 档案列表与详情按授课课程隔离。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var teacher1Students = await GetJsonAsync(client, "/api/archive/students");
        var teacher1Ids = teacher1Students.EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToHashSet();
        Assert.Contains(studentBId, teacher1Ids);
        Assert.DoesNotContain(studentAId, teacher1Ids);
        var teacher1StudentB = teacher1Students.EnumerateArray().First(x => x.GetProperty("id").GetInt32() == studentBId);
        Assert.Equal(JsonValueKind.Null, teacher1StudentB.GetProperty("totalScore").ValueKind);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
        var teacher2Students = await GetJsonAsync(client, "/api/archive/students");
        var teacher2Ids = teacher2Students.EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToHashSet();
        Assert.Contains(studentAId, teacher2Ids);
        Assert.DoesNotContain(studentBId, teacher2Ids);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/student/{studentAId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/archive/student/{studentBId}")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAToken);
        var ownList = await GetJsonAsync(client, "/api/archive/students");
        Assert.Single(ownList.EnumerateArray());
        Assert.Equal(studentAId, ownList[0].GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/student/{studentBId}")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
        var scopedArchive = await GetJsonAsync(client, $"/api/archive/student/{studentAId}");
        Assert.Equal("teacher_courses", scopedArchive.GetProperty("evaluation").GetProperty("scope").GetString());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAToken);
        var ownArchive = await GetJsonAsync(client, "/api/archive/student");
        Assert.Equal("all_courses", ownArchive.GetProperty("evaluation").GetProperty("scope").GetString());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/archive/student/{studentAId}")).StatusCode);

        // 3. 学生只在教师二课程中提交作品；教师一不可见、不可批阅。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAToken);
        using var workForm = new MultipartFormDataContent();
        workForm.Add(new StringContent(teacher2CourseId), "courseId");
        workForm.Add(new StringContent(teacher2TaskId.ToString()), "taskId");
        workForm.Add(new StringContent("game_art"), "submissionType");
        workForm.Add(new StringContent("教师二课程隔离作品"), "title");
        workForm.Add(new StringContent("权限隔离测试"), "description");
        var workResp = await client.PostAsync("/api/works", workForm);
        workResp.EnsureSuccessStatusCode();
        var work = await workResp.Content.ReadFromJsonAsync<JsonElement>();
        var workId = work.GetProperty("id").GetInt32();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var teacher1Works = await GetJsonAsync(client, "/api/works");
        Assert.DoesNotContain(teacher1Works.EnumerateArray(), w => w.GetProperty("id").GetInt32() == workId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
        var teacher2Works = await GetJsonAsync(client, "/api/works");
        Assert.Contains(teacher2Works.EnumerateArray(), w => w.GetProperty("id").GetInt32() == workId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentBToken);
        var studentBWorks = await GetJsonAsync(client, "/api/works");
        Assert.DoesNotContain(studentBWorks.EnumerateArray(), w => w.GetProperty("id").GetInt32() == workId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var forbiddenGrade = await client.PostAsJsonAsync($"/api/works/{workId}/feedback", new
        {
            score = 90,
            teacherFeedback = "越权批阅",
            status = "graded"
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenGrade.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
        var allowedGrade = await client.PostAsJsonAsync($"/api/works/{workId}/feedback", new
        {
            score = 91,
            teacherFeedback = "课程负责教师批阅通过",
            status = "graded"
        });
        allowedGrade.EnsureSuccessStatusCode();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminWorks = await GetJsonAsync(client, "/api/works");
        Assert.Contains(adminWorks.EnumerateArray(), w => w.GetProperty("id").GetInt32() == workId);

        // 4. 课程管理接口不能跨教师操作；课程列表也只返回本人课程。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var t1CourseList = await GetJsonAsync(client, "/api/courses?teachingOnly=true");
        var t1CourseIds = t1CourseList.EnumerateArray().Select(c => c.GetProperty("id").GetInt32()).ToHashSet();
        Assert.Contains(int.Parse(teacher1CourseId), t1CourseIds);
        Assert.DoesNotContain(int.Parse(teacher2CourseId), t1CourseIds);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/courses/{teacher2CourseId}/publish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/courses/{teacher2CourseId}/tasks", JsonContent.Create(new
        {
            chapterIndex = 2,
            chapterTitle = "越权章节",
            sectionTitle = "越权小节",
            taskTitle = "越权任务",
            taskType = "video",
            durationSeconds = 1800
        }))).StatusCode);

        // 5. 学生不能访问未发布课程详情。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentBToken);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/courses/{teacher1CourseId}")).StatusCode);

        // 6. 全校大数据看板仅管理员可见，教师和学生不能读取全员排行。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/analytics/dashboard")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/analytics/dashboard")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/analytics/dashboard")).StatusCode);

        // 7. 全局权重仅管理员可改。
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher1Token);
        var teacherWeights = await client.PostAsJsonAsync("/api/archive/weights", new
        {
            process = 20.0,
            task = 20.0,
            exam = 20.0,
            homework = 30.0,
            attendance = 10.0
        });
        Assert.Equal(HttpStatusCode.Forbidden, teacherWeights.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminWeights = await client.PostAsJsonAsync("/api/archive/weights", new
        {
            process = 20.0,
            task = 20.0,
            exam = 20.0,
            homework = 30.0,
            attendance = 10.0
        });
        adminWeights.EnsureSuccessStatusCode();
    }
}
