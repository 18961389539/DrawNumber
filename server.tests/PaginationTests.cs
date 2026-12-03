using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class PaginationTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public PaginationTests(CustomWebAppFactory factory) => _factory = factory;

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
    public async Task Admin_Student_List_Returns_Paged_Results()
    {
        var client = _factory.CreateClient();
        var token = await LoginAsAsync(client, "admin", "Admin123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var page1 = await GetJsonAsync(client, "/api/admin/students?page=1&pageSize=2");
        Assert.Equal(1, page1.GetProperty("page").GetInt32());
        Assert.Equal(2, page1.GetProperty("pageSize").GetInt32());
        var total = page1.GetProperty("total").GetInt32();
        Assert.True(total >= 6);
        var page1Ids = page1.GetProperty("students").EnumerateArray()
            .Select(x => x.GetProperty("id").GetInt32()).ToHashSet();
        Assert.Equal(2, page1Ids.Count);
        Assert.True(page1.GetProperty("students").GetArrayLength() <= 2);

        var page2 = await GetJsonAsync(client, "/api/admin/students?page=2&pageSize=2");
        var page2Ids = page2.GetProperty("students").EnumerateArray()
            .Select(x => x.GetProperty("id").GetInt32()).ToHashSet();
        Assert.Empty(page1Ids.Intersect(page2Ids));

        var page99 = await GetJsonAsync(client, "/api/admin/students?page=99&pageSize=2");
        Assert.Equal(0, page99.GetProperty("students").GetArrayLength());
        Assert.Equal(total, page99.GetProperty("total").GetInt32());
    }
}
