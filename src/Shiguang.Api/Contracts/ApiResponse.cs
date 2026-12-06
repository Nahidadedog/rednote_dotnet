using Shiguang.Core.Errors;

namespace Shiguang.Api.Contracts;

/// <summary>统一响应信封，与 Go 端 {code,message,data,success} 契约一致。</summary>
public sealed record ApiResponse(int Code, string Message, object? Data, bool Success)
{
    public static ApiResponse Ok(object? data = null) =>
        new(AppError.CodeSuccess, string.Empty, data, true);

    public static ApiResponse Fail(AppError error) =>
        new(error.Code, error.Message, null, false);

    public static ApiResponse Page(object results, object paging) =>
        Ok(new { results, paging });
}
