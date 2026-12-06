namespace Shiguang.Core.Errors;

/// <summary>
/// 业务错误，对应 Go 端 errs.CodeError。不可变。
/// </summary>
public sealed record AppError(int Code, string Message)
{
    public const int CodeSuccess = 0;
    public const int CodeInternalError = 500;
    public const int CodeParamsError = 400;
    public const int CodeNotLogin = 401;
    public const int CodeNoPermission = 403;
    public const int CodeNotFound = 404;
}

/// <summary>错误构造器，纯函数集合。</summary>
public static class AppErrors
{
    public static AppError Params(string message) => new(AppError.CodeParamsError, message);
    public static AppError NotLogin() => new(AppError.CodeNotLogin, "请先登录");
    public static AppError NoPermission() => new(AppError.CodeNoPermission, "无权限");
    public static AppError NotFound(string message) => new(AppError.CodeNotFound, message);
    public static AppError Internal(string message) => new(AppError.CodeInternalError, message);

    /// <summary>把未知异常归一成内部错误，保持错误码契约。</summary>
    public static AppError From(Exception ex) =>
        ex is AppErrorException aee
            ? aee.Error
            : Internal(ex.Message);
}

/// <summary>在无法返回 Result 的底层位置抛出、再于边界统一捕获的错误载体。</summary>
public sealed class AppErrorException(AppError error) : Exception(error.Message)
{
    public AppError Error { get; } = error;
}
