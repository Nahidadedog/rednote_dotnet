using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.FileProviders;
using Shiguang.Api.Auth;
using Shiguang.Api.Endpoints;
using Shiguang.Api.Middleware;
using Shiguang.Core;
using Shiguang.Core.Caching;
using Shiguang.Core.Common;
using Shiguang.Core.Configuration;
using Shiguang.Core.Data;
using Shiguang.Core.Search;

// ---------- 配置 ----------
var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AppSettings>(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserAccessor, CurrentUserAccessor>();
builder.Services.AddShiguangCore();

// JSON：camelCase，枚举转数字，与前端契约一致
builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

builder.Services.AddCors();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// ---------- 启动期初始化：建表 + ES 索引（失败不致命，服务可降级启动） ----------
var settings = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AppSettings>>().Value;

try
{
    await app.Services.GetRequiredService<SchemaMigrator>().MigrateAsync();
}
catch (Exception ex)
{
    app.Logger.LogCritical("数据库初始化失败，请确认 PostgreSQL 已启动：{Message}", ex.Message);
    throw;
}

var searchService = app.Services.GetRequiredService<INoteSearchService>();
await searchService.EnsureIndexAsync();

// ---------- 中间件管线（函数式风格：从外到内的纯洋葱结构） ----------
app.UseMiddleware<ExceptionMiddleware>();

var origins = settings.AllowedOrigins;
app.UseCors(policy =>
{
    if (origins.Length == 0 || origins.Contains("*"))
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    else
        policy.WithOrigins(origins).AllowCredentials().AllowAnyHeader()
              .WithExposedHeaders("*")
              .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS", "HEAD")
              .SetPreflightMaxAge(TimeSpan.FromSeconds(600));
});

app.UseMiddleware<JwtAuthMiddleware>();

// 上传文件静态访问：/uploads → 本地 uploadDir（对应 Go app.Static）
Directory.CreateDirectory(settings.UploadDir);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.GetFullPath(settings.UploadDir)),
    RequestPath = "/uploads",
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ---------- 路由：全部挂在 /api 下 ----------
var api = app.MapGroup("/api");
api.MapAuth();
api.MapNotes();
api.MapComments();
api.MapActions();
api.MapUpload();

app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }));

app.Run($"http://0.0.0.0:{settings.Port}");

/// <summary>供集成测试引用 Program。</summary>
public partial class Program { }
