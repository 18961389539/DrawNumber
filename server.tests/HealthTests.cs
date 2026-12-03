using System.Net.Http.Json;
using System.Text.Json;

namespace DigitalPainting.Tests;

[Collection("ApiIntegration")]
public class HealthTests : IClassFixture<CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    public HealthTests(CustomWebAppFactory factory) => _factory = factory;

    [Fact]
    public async Task Liveness_And_Readiness_Report_Business_Availability()
    {
        var client = _factory.CreateClient();

        var liveResp = await client.GetAsync("/api/health");
        liveResp.EnsureSuccessStatusCode();
        var live = await liveResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", live.GetProperty("status").GetString());

        var readyResp = await client.GetAsync("/api/health/ready?deep=true");
        readyResp.EnsureSuccessStatusCode();
        var ready = await readyResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ready", ready.GetProperty("status").GetString());
        Assert.Equal(0, ready.GetProperty("failures").GetArrayLength());

        var names = ready.GetProperty("checks").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString())
            .ToHashSet();
        Assert.Contains("database", names);
        Assert.Contains("storage", names);
        Assert.Contains("auth", names);
        Assert.Contains("resource", names);
    }
}
