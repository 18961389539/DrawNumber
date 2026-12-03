using DigitalPainting.Api.Data;
using DigitalPainting.Api.Serialization;
using DigitalPainting.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

if (args.Length == 2 && args[0] == "--verify-db")
{
    Environment.ExitCode = await DbVerifier.VerifyAsync(args[1]) ? 0 : 1;
    return;
}

if (args.Length == 2 && args[0] == "--checkpoint-db")
{
    Environment.ExitCode = await DbMaintenance.CheckpointAsync(args[1]) ? 0 : 1;
    return;
}

var builder = WebApplication.CreateBuilder(args);

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "Data");
var storageDir = Path.Combine(builder.Environment.ContentRootPath, "Storage");
Directory.CreateDirectory(dataDir);
Directory.CreateDirectory(storageDir);

builder.Services.AddDbContext<AppDbContext>((sp, opt) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var dbPath = cfg["DatabasePath"] ?? Path.Combine(dataDir, "platform.db");
    opt.UseSqlite($"Data Source={dbPath}");
});

builder.Services.AddSingleton<JwtService>();
builder.Services.AddSingleton<MediaTicketService>();
builder.Services.AddScoped<AccessScopeService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtService>((opt, jwt) =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "DigitalPaintingPlatform",
            ValidAudience = "DigitalPaintingUsers",
            IssuerSigningKey = jwt.GetKey()
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers()
    .AddJsonOptions(opt => opt.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter()));
builder.Services.AddOpenApi();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
        // 生产环境未配置跨域来源时仅允许同源访问，不再默认放开任意来源。
    });
});

var app = builder.Build();

// 启动时强制解析一次，缺少或过短的 Jwt:Secret 会直接阻止服务启动。
app.Services.GetRequiredService<JwtService>();

var seedDemoData = builder.Configuration.GetValue<bool?>("Seed:DemoData") ?? app.Environment.IsDevelopment();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DbInitializer.MigrateWithBaselineAsync(db);

    if (seedDemoData)
    {
        await DbSeeder.SeedAsync(db, storageDir);
    }
    else
    {
        DbSeeder.EnsureStorage(storageDir);
        await DbSeeder.EnsureAdminAsync(db, builder.Configuration);
    }

    // 五维权重是全局独立配置，首次启动时确保存在默认记录。
    await EvaluationService.EnsureWeightsAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();

// 封面、头像、学生作品需要直接在页面中展示，保持静态访问；
// 课程工程包与附件（packs / attachments）仅允许通过带鉴权的下载接口读取。
foreach (var publicDir in new[] { "covers", "avatars", "works" })
{
    var dir = Path.Combine(storageDir, publicDir);
    Directory.CreateDirectory(dir);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(dir),
        RequestPath = $"/storage/{publicDir}"
    });
}

var wwwroot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (Directory.Exists(wwwroot))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

if (Directory.Exists(wwwroot))
{
    app.MapFallbackToFile("index.html");
}

app.Run();

public partial class Program { }
