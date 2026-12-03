using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class UiDataContractTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public UiDataContractTests(CustomWebAppFactory factory) => _factory = factory;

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
    public async Task Student_Next_Step_And_Exam_Deadline_Data_Is_Available()
    {
        var client = _factory.CreateClient();
        var token = await LoginAsAsync(client, "student1", "Student123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var courses = await GetJsonAsync(client, "/api/learning/my-courses");
        Assert.True(courses.GetArrayLength() > 0);
        var first = courses[0];
        Assert.True(first.GetProperty("totalTaskCount").GetInt32() > 0);
        Assert.True(first.TryGetProperty("continueTaskId", out _));
        Assert.Contains(first.GetProperty("continueMode").GetString(), new[] { "resume", "next", "done" });

        var withHomework = courses.EnumerateArray()
            .FirstOrDefault(c => c.GetProperty("pendingHomeworkCount").GetInt32() > 0);
        Assert.NotEqual(JsonValueKind.Undefined, withHomework.ValueKind);
        Assert.True(withHomework.GetProperty("nextHomeworkTaskId").GetInt32() > 0);

        var exams = await GetJsonAsync(client, "/api/exams/my");
        Assert.True(exams.GetArrayLength() > 0);
        var exam = exams.EnumerateArray().First(e => e.GetProperty("status").GetString() == "unsubmitted");
        Assert.True(exam.TryGetProperty("openEndAt", out var openEndAt));
        Assert.True(openEndAt.GetDateTime() > DateTime.UtcNow.AddDays(-1));
    }

    [Fact]
    public async Task Portal_Home_Includes_Public_Work_Previews()
    {
        var client = _factory.CreateClient();
        var home = await GetJsonAsync(client, "/api/portal/home");
        var works = home.GetProperty("recentWorks");
        Assert.True(works.GetArrayLength() > 0);
        var work = works[0];
        Assert.False(string.IsNullOrWhiteSpace(work.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(work.GetProperty("previewImageUrl").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(work.GetProperty("courseTitle").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(work.GetProperty("studentName").GetString()));
    }
}
