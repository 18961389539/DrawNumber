using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace DigitalPainting.Tests;

public class CustomWebAppFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempDb = Path.Combine(Path.GetTempPath(), $"dp_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabasePath"] = _tempDb,
                ["Seed:DemoData"] = "true",
                ["Jwt:Secret"] = "IntegrationTest_DigitalPainting_Jwt_Secret_2026_AtLeast32!"
            });
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        try { if (File.Exists(_tempDb)) File.Delete(_tempDb); } catch { }
    }
}

[Collection("ApiIntegration")]
public class ApiIntegrationTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public ApiIntegrationTests(CustomWebAppFactory factory) => _factory = factory;

    private async Task<string> LoginAsAsync(HttpClient client, string account, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { account, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task SeedData_Meets_9Courses_36Packs_PbrDemo_And_Hardware()
    {
        var client = _factory.CreateClient();
        var home = await client.GetFromJsonAsync<JsonElement>("/api/portal/home");
        Assert.Equal(9, home.GetProperty("summary").GetProperty("courseCount").GetInt32());
        Assert.Equal(36, home.GetProperty("summary").GetProperty("resourcePackCount").GetInt32());

        var comp = await client.GetFromJsonAsync<JsonElement>("/api/hardware/compliance");
        Assert.True(comp.GetProperty("platformMetrics").GetProperty("pbrDemoLessonsAtLeast30Min").GetInt32() >= 2);
        Assert.Equal(6, comp.GetProperty("platformMetrics").GetProperty("hardwareKitsCount").GetInt32());
        Assert.Equal(5, comp.GetProperty("copyrightCertificates").GetArrayLength());
    }

    [Fact]
    public async Task Learning_Works_Exams_And_AdminExcel_FullClosedLoops()
    {
        var client = _factory.CreateClient();

        // 1. Student Login & Check 3-State Exams
        var stuToken = await LoginAsAsync(client, "student1", "Student123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);

        var myExams = await client.GetFromJsonAsync<JsonElement>("/api/exams/my");
        var statuses = myExams.EnumerateArray().Select(e => e.GetProperty("status").GetString()).ToHashSet();
        Assert.Contains("graded", statuses);
        Assert.Contains("ungraded", statuses);
        Assert.Contains("unsubmitted", statuses);

        // 2. Enroll, Download Project Pack Zip, Send Heartbeat & Save Shared Note
        var courseDetail = await client.GetFromJsonAsync<JsonElement>("/api/courses/9");
        var qrUri = courseDetail.GetProperty("course").GetProperty("qrCodeDataUri").GetString();
        Assert.StartsWith("data:image/svg+xml;base64,", qrUri);

        var firstFileId = courseDetail.GetProperty("resources")[0].GetProperty("id").GetInt32();
        var dlResp = await client.GetAsync($"/api/courses/files/{firstFileId}/download");
        dlResp.EnsureSuccessStatusCode();
        var zipBytes = await dlResp.Content.ReadAsByteArrayAsync();
        Assert.True(zipBytes.Length > 50);

        var firstTaskId = courseDetail.GetProperty("tasks")[0].GetProperty("id").GetInt32();
        var hbResp = await client.PostAsJsonAsync("/api/learning/heartbeat", new
        {
            courseId = 9,
            taskId = firstTaskId,
            deltaSeconds = 60,
            lastPositionSeconds = 120,
            markCompleted = true,
            deviceType = "ipad"
        });
        hbResp.EnsureSuccessStatusCode();

        var noteResp = await client.PostAsJsonAsync("/api/learning/notes", new
        {
            courseId = 9,
            taskId = firstTaskId,
            content = "集成测试共享笔记内容",
            isSharedToClassmates = true
        });
        noteResp.EnsureSuccessStatusCode();

        // 3. Submit Game Art Work & Request Appointment, then Teacher Annotates & Completes
        using var workForm = new MultipartFormDataContent();
        workForm.Add(new StringContent("9"), "courseId");
        workForm.Add(new StringContent(firstTaskId.ToString()), "taskId");
        workForm.Add(new StringContent("game_art"), "submissionType");
        workForm.Add(new StringContent("测试机甲角色概念图"), "title");
        workForm.Add(new StringContent("测试提交描述"), "description");
        var workRes = await client.PostAsync("/api/works", workForm);
        workRes.EnsureSuccessStatusCode();
        var workJson = await workRes.Content.ReadFromJsonAsync<JsonElement>();
        var hwId = workJson.GetProperty("id").GetInt32();

        var apptRes = await client.PostAsJsonAsync($"/api/works/{hwId}/appointments", new
        {
            preferredTime = "2026-12-05 15:00",
            topicNote = "请教肩甲高光"
        });
        apptRes.EnsureSuccessStatusCode();
        var apptId = (await apptRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // Teacher login -> Create/Publish course, grade work + annotation, confirm appointment
        var teacherToken = await LoginAsAsync(client, "teacher1", "Teacher123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);

        var gradeWorkRes = await client.PostAsJsonAsync($"/api/works/{hwId}/feedback", new
        {
            score = 93,
            teacherFeedback = "结构清晰，光影对比到位",
            status = "graded",
            annotationImageDataUrl = "data:image/png;base64,iVBORw0KGgo=",
            annotationNotesJson = "[]"
        });
        gradeWorkRes.EnsureSuccessStatusCode();

        var updApptRes = await client.PutAsJsonAsync($"/api/works/appointments/{apptId}", new
        {
            status = "completed",
            feedbackConclusion = "已完成一对一圈点批注指导"
        });
        updApptRes.EnsureSuccessStatusCode();

        // 4. Admin login -> Avatar format rejection, Excel batch import (skip & overwrite), Big Data Analytics
        var adminToken = await LoginAsAsync(client, "admin", "Admin123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        using var badAvatarForm = new MultipartFormDataContent();
        badAvatarForm.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("bad")), "file", "bad.txt");
        var badAvatarRes = await client.PostAsync("/api/admin/students/4/avatar", badAvatarForm);
        Assert.Equal(HttpStatusCode.BadRequest, badAvatarRes.StatusCode);

        // Create an Excel file in memory with 1 existing student and 1 new student
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Students");
        ws.Cell(1, 1).Value = "邮箱地址";
        ws.Cell(1, 2).Value = "学生名";
        ws.Cell(1, 3).Value = "密码";
        ws.Cell(1, 4).Value = "学生权限";
        ws.Cell(1, 5).Value = "部门名称";
        ws.Cell(2, 1).Value = "chen.haoran@school.edu.cn";
        ws.Cell(2, 2).Value = "陈浩然(更新)";
        ws.Cell(2, 3).Value = "";
        ws.Cell(2, 4).Value = "高级实训权限";
        ws.Cell(2, 5).Value = "数字媒体学院";
        ws.Cell(3, 1).Value = "new_import@school.edu.cn";
        ws.Cell(3, 2).Value = "导入测试生";
        ws.Cell(3, 3).Value = "Student123!";
        ws.Cell(3, 4).Value = "标准实训权限";
        ws.Cell(3, 5).Value = "游戏美术教研室";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);

        using var importForm = new MultipartFormDataContent();
        importForm.Add(new ByteArrayContent(ms.ToArray()), "file", "batch.xlsx");
        importForm.Add(new StringContent("skip"), "conflictStrategy");
        var importRes = await client.PostAsync("/api/admin/students/batch-import", importForm);
        importRes.EnsureSuccessStatusCode();
        var importRaw = await importRes.Content.ReadAsStringAsync();
        var importJson = JsonSerializer.Deserialize<JsonElement>(importRaw);
        Assert.True(importJson.GetProperty("createdCount").GetInt32() == 1, importRaw);
        Assert.True(importJson.GetProperty("skippedCount").GetInt32() == 1, importRaw);

        // Now re-import with overwrite strategy -> existing 2 students should be updated
        using var overwriteForm = new MultipartFormDataContent();
        overwriteForm.Add(new ByteArrayContent(ms.ToArray()), "file", "batch.xlsx");
        overwriteForm.Add(new StringContent("overwrite"), "conflictStrategy");
        var ovRes = await client.PostAsync("/api/admin/students/batch-import", overwriteForm);
        ovRes.EnsureSuccessStatusCode();
        var ovRaw = await ovRes.Content.ReadAsStringAsync();
        var ovJson = JsonSerializer.Deserialize<JsonElement>(ovRaw);
        Assert.True(ovJson.GetProperty("updatedCount").GetInt32() == 2, ovRaw);

        var dash = await client.GetFromJsonAsync<JsonElement>("/api/analytics/dashboard?dimension=this_month");
        Assert.True(dash.GetProperty("kpis").GetProperty("userTotal").GetInt32() >= 10);
        Assert.True(dash.GetProperty("personalRanking").GetArrayLength() > 0);
        Assert.True(dash.GetProperty("deptRanking").GetArrayLength() == 3);
    }
}
