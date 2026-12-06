using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Shiguang.Api.Contracts;
using Shiguang.Core.Errors;

namespace Shiguang.Api.Middleware;

/// <summary>兜底异常处理：任何未预期异常仍返回统一信封（500 业务码），不泄露堆栈。</summary>
public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "未处理异常：{Message}", ex.Message);
            context.Response.StatusCode = StatusCodes.Status200OK; // 与 Go 版一致：HTTP 200 + 业务码
            context.Response.ContentType = "application/json; charset=utf-8";
            var payload = ApiResponse.Fail(new AppError(AppError.CodeInternalError, "服务器内部错误"));
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
        }
    }
}
