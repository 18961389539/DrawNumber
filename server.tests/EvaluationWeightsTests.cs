using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DigitalPainting.Api.Data;
using DigitalPainting.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class EvaluationWeightsTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public EvaluationWeightsTests(CustomWebAppFactory factory) => _factory = factory;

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

    [Fact]
    public async Task Weights_Are_Persisted_And_Recalculation_Uses_Saved_Config()
    {
        var client = _factory.CreateClient();
        var adminToken = await LoginAsAsync(client, "admin", "Admin123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        try
        {
            var saveResp = await client.PostAsJsonAsync("/api/archive/weights", new
            {
                process = 10.0,
                task = 10.0,
                exam = 10.0,
                homework = 60.0,
                attendance = 10.0
            });
            saveResp.EnsureSuccessStatusCode();

            var first = await GetJsonAsync(client, "/api/archive/student/4");
            var firstEval = first.GetProperty("evaluation");
            Assert.Equal(60.0, firstEval.GetProperty("weights").GetProperty("homework").GetDouble());
            Assert.True(firstEval.GetProperty("persisted").GetBoolean());
            var firstUpdatedAt = firstEval.GetProperty("updatedAt").GetDateTime();

            await Task.Delay(1100);
            var second = await GetJsonAsync(client, "/api/archive/student/4");
            Assert.Equal(firstUpdatedAt, second.GetProperty("evaluation").GetProperty("updatedAt").GetDateTime());

            // 学生提交笔记会触发重算，必须继续使用已保存的全局权重。
            var stuToken = await LoginAsAsync(client, "student1", "Student123!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
            var course = await GetJsonAsync(client, "/api/courses/9");
            var taskId = course.GetProperty("tasks")[0].GetProperty("id").GetInt32();
            var noteResp = await client.PostAsJsonAsync("/api/learning/notes", new
            {
                courseId = 9,
                taskId,
                content = $"权重持久化测试笔记 {Guid.NewGuid():N}",
                isSharedToClassmates = false
            });
            noteResp.EnsureSuccessStatusCode();

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            var afterRecalc = await GetJsonAsync(client, "/api/archive/student/4");
            var afterEval = afterRecalc.GetProperty("evaluation");
            Assert.Equal(60.0, afterEval.GetProperty("weights").GetProperty("homework").GetDouble());

            var process = afterEval.GetProperty("processScore").GetDouble();
            var task = afterEval.GetProperty("taskCompletionScore").GetDouble();
            var exam = afterEval.GetProperty("theoryExamScore").GetDouble();
            var homework = afterEval.GetProperty("homeworkScore").GetDouble();
            var attendance = afterEval.GetProperty("attendanceScore").GetDouble();
            var expectedTotal = Math.Round((process * 10 + task * 10 + exam * 10 + homework * 60 + attendance * 10) / 100, 1);
            Assert.Equal(expectedTotal, afterEval.GetProperty("totalScore").GetDouble());

            // 新的 DbContext 作用域模拟服务重启后读取配置。
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await EvaluationService.GetWeightsAsync(db);
            Assert.Equal(60.0, persisted.Homework);
        }
        finally
        {
            await client.PostAsJsonAsync("/api/archive/weights", new
            {
                process = 20.0,
                task = 20.0,
                exam = 20.0,
                homework = 30.0,
                attendance = 10.0
            });
        }
    }

    [Fact]
    public async Task Archive_Read_Does_Not_Create_Evaluation_Record()
    {
        var client = _factory.CreateClient();
        var adminToken = await LoginAsAsync(client, "admin", "Admin123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var email = $"archive_readonly_{Guid.NewGuid():N}@school.edu.cn";
        var addResp = await client.PostAsJsonAsync("/api/admin/students", new
        {
            email,
            displayName = "档案只读测试生",
            password = "Student123!",
            confirmPassword = "Student123!",
            studentPermission = "标准实训权限",
            departmentId = 1
        });
        addResp.EnsureSuccessStatusCode();
        var added = await addResp.Content.ReadFromJsonAsync<JsonElement>();
        var studentId = added.GetProperty("id").GetInt32();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var eval = await db.StudentEvaluations.FirstOrDefaultAsync(e => e.UserId == studentId);
            if (eval != null)
            {
                db.StudentEvaluations.Remove(eval);
                await db.SaveChangesAsync();
            }
        }

        var archive = await GetJsonAsync(client, $"/api/archive/student/{studentId}");
        Assert.False(archive.GetProperty("evaluation").GetProperty("persisted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, archive.GetProperty("evaluation").GetProperty("updatedAt").ValueKind);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.StudentEvaluations.AnyAsync(e => e.UserId == studentId));
        }
    }

    [Fact]
    public async Task Teacher_Cannot_Change_Global_Weights()
    {
        var client = _factory.CreateClient();
        var teacherToken = await LoginAsAsync(client, "teacher1", "Teacher123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);

        var resp = await client.PostAsJsonAsync("/api/archive/weights", new
        {
            process = 20.0,
            task = 20.0,
            exam = 20.0,
            homework = 30.0,
            attendance = 10.0
        });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }
}
