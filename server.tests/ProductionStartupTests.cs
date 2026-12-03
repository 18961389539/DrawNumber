using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace DigitalPainting.Tests;

public class ProductionLikeFactory : CustomWebAppFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:DemoData"] = "false",
                ["Bootstrap:AdminUsername"] = "rootadmin",
                ["Bootstrap:AdminPassword"] = "RootAdmin123!",
                ["Bootstrap:AdminEmail"] = "rootadmin@school.edu.cn"
            });
        });
    }
}

[Collection("ApiIntegration")]
public class ProductionStartupTests : IClassFixture<ProductionLikeFactory>
{
    private readonly ProductionLikeFactory _factory;
    public ProductionStartupTests(ProductionLikeFactory factory) => _factory = factory;

    [Fact]
    public async Task Demo_Seed_Is_Disabled_And_Bootstrap_Admin_Can_Login()
    {
        var client = _factory.CreateClient();

        var demo = await client.GetAsync("/api/auth/demo-accounts");
        Assert.Equal(HttpStatusCode.NotFound, demo.StatusCode);

        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            account = "rootadmin",
            password = "RootAdmin123!"
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("admin", doc.GetProperty("user").GetProperty("role").GetString());

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.GetProperty("token").GetString());
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("rootadmin", me.GetProperty("username").GetString());
    }
}
