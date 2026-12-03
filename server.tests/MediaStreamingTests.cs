using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class MediaStreamingTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public MediaStreamingTests(CustomWebAppFactory factory) => _factory = factory;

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
    public async Task Lesson_Video_And_File_Download_Use_Signed_Range_Requests()
    {
        var client = _factory.CreateClient();
        string? uploadedRelative = null;

        try
        {
            var teacherToken = await LoginAsAsync(client, "teacher1", "Teacher123!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);

            var courseResp = await client.PostAsJsonAsync("/api/courses", new
            {
                title = $"媒体流测试课程 {Guid.NewGuid():N}",
                category = "数字绘画实训",
                courseType = "录播实训课",
                teachingPlanName = "媒体流测试计划",
                description = "验证签名票据与 Range 播放",
                requiredHours = 2.0
            });
            courseResp.EnsureSuccessStatusCode();
            var course = await courseResp.Content.ReadFromJsonAsync<JsonElement>();
            var courseId = course.GetProperty("id").GetInt32();

            var detail = await GetJsonAsync(client, $"/api/courses/{courseId}");
            var taskId = detail.GetProperty("tasks")[0].GetProperty("id").GetInt32();

            var mediaBytes = new byte[64 * 1024];
            new Random(20261202).NextBytes(mediaBytes);
            using var uploadForm = new MultipartFormDataContent();
            uploadForm.Add(new ByteArrayContent(mediaBytes), "file", "lesson-1080p.mp4");
            var uploadResp = await client.PostAsync($"/api/courses/{courseId}/tasks/{taskId}/media", uploadForm);
            uploadResp.EnsureSuccessStatusCode();
            var upload = await uploadResp.Content.ReadFromJsonAsync<JsonElement>();
            uploadedRelative = upload.GetProperty("mediaUrl").GetString();

            var ticketResp = await client.GetAsync($"/api/media/tasks/{taskId}/ticket");
            ticketResp.EnsureSuccessStatusCode();
            var ticket = await ticketResp.Content.ReadFromJsonAsync<JsonElement>();
            var streamUrl = ticket.GetProperty("url").GetString()!;

            client.DefaultRequestHeaders.Authorization = null;
            var rangeReq = new HttpRequestMessage(HttpMethod.Get, streamUrl);
            rangeReq.Headers.Range = new RangeHeaderValue(0, 1023);
            var rangeResp = await client.SendAsync(rangeReq);
            Assert.Equal(HttpStatusCode.PartialContent, rangeResp.StatusCode);
            Assert.Equal("video/mp4", rangeResp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(0, rangeResp.Content.Headers.ContentRange?.From);
            Assert.Equal(1023, rangeResp.Content.Headers.ContentRange?.To);
            Assert.Equal(mediaBytes.Length, rangeResp.Content.Headers.ContentRange?.Length);

            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.GetAsync($"/api/media/tasks/{taskId}/stream?ticket=invalid")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.GetAsync($"/api/media/tasks/{taskId}/stream")).StatusCode);

            // 工程包下载：学生只能下载已选课程，教师只能下载本人课程。
            var studentToken = await LoginAsAsync(client, "student1", "Student123!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
            var course9 = await GetJsonAsync(client, "/api/courses/9");
            var fileId = course9.GetProperty("resources")[0].GetProperty("id").GetInt32();

            var fileTicketResp = await client.GetAsync($"/api/media/files/{fileId}/ticket");
            fileTicketResp.EnsureSuccessStatusCode();
            var fileTicket = await fileTicketResp.Content.ReadFromJsonAsync<JsonElement>();
            var downloadUrl = fileTicket.GetProperty("url").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(fileTicket.GetProperty("fileName").GetString()));

            client.DefaultRequestHeaders.Authorization = null;
            var fileRangeReq = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            fileRangeReq.Headers.Range = new RangeHeaderValue(0, 15);
            var fileRangeResp = await client.SendAsync(fileRangeReq);
            Assert.Equal(HttpStatusCode.PartialContent, fileRangeResp.StatusCode);
            var chunk = await fileRangeResp.Content.ReadAsByteArrayAsync();
            Assert.Equal(16, chunk.Length);

            var teacher2Token = await LoginAsAsync(client, "teacher2", "Teacher123!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacher2Token);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.GetAsync($"/api/media/files/{fileId}/ticket")).StatusCode);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(uploadedRelative))
            {
                var env = _factory.Services.GetRequiredService<IWebHostEnvironment>();
                var fullPath = Path.Combine(env.ContentRootPath, "Storage",
                    uploadedRelative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(fullPath)) File.Delete(fullPath);
                var dir = Path.GetDirectoryName(fullPath);
                if (dir != null && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                    Directory.Delete(dir);
            }
        }
    }
}
