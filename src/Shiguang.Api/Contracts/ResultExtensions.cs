using Shiguang.Api.Contracts;
using Shiguang.Core.Common;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;

namespace Shiguang.Api.Contracts;

/// <summary>把领域 Result 映射为 HTTP 响应的纯扩展。</summary>
public static class ResultExtensions
{
    public static ApiResponse ToResponse<T>(this Result<T> result) =>
        result.IsSuccess ? ApiResponse.Ok(result.Value) : ApiResponse.Fail(result.Error!);

    public static ApiResponse ToResponse(this Result<Unit> result) =>
        result.IsSuccess ? ApiResponse.Ok() : ApiResponse.Fail(result.Error!);

    public static ApiResponse ToPageResponse<T>(this PageResult<T> page) =>
        ApiResponse.Page(page.Results, page.Paging);

    public static ApiResponse Error(AppError error) => ApiResponse.Fail(error);
}
