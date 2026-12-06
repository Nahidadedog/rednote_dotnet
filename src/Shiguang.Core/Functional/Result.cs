using Shiguang.Core.Errors;

namespace Shiguang.Core.Functional;

/// <summary>
/// 无返回值时使用的“单位类型”（函数式编程中的 Unit）。
/// </summary>
public readonly record struct Unit
{
    public static Unit Value { get; } = new();
}

/// <summary>
/// 轻量 Result 单子，用于铁路导向编程（Railway Oriented Programming）。
/// 不可值类型；成功携带 <typeparamref name="T"/>，失败携带 <see cref="AppError"/>。
/// </summary>
public readonly struct Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public AppError? Error { get; }

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static Result<T> Ok(T value) => new(true, value, null);
    public static Result<T> Fail(AppError error) => new(false, default, error);

    /// <summary>成功取值，失败取错误，二选一。</summary>
    public T Match(Func<AppError, T> onError, Func<T, T> onSuccess) =>
        IsSuccess ? onSuccess(Value!) : onError(Error!);

    public static implicit operator Result<T>(T value) => Ok(value);
    public static implicit operator Result<T>(AppError error) => Fail(error);
}

/// <summary>无返回值结果的快捷别名。</summary>
public static class Results
{
    public static Result<Unit> Ok() => Result<Unit>.Ok(Unit.Value);
    public static Result<Unit> Fail(AppError error) => Result<Unit>.Fail(error);
}

public static class ResultExtensions
{
    /// <summary>绑定（Monadic Bind）：成功则继续下一个可能失败的操作，失败则短路传递。</summary>
    public static Result<TOut> Bind<TIn, TOut>(
        this Result<TIn> source, Func<TIn, Result<TOut>> binder) =>
        source.IsSuccess
            ? binder(source.Value!)
            : Result<TOut>.Fail(source.Error!);

    /// <summary>映射（Functor Map）：成功时对值做纯转换。</summary>
    public static Result<TOut> Map<TIn, TOut>(
        this Result<TIn> source, Func<TIn, TOut> mapper) =>
        source.IsSuccess
            ? Result<TOut>.Ok(mapper(source.Value!))
            : Result<TOut>.Fail(source.Error!);

    /// <summary>副作用消费：成功/失败各自执行，不改变结果，便于日志。</summary>
    public static Result<T> Tee<T>(
        this Result<T> source, Action<T> onSuccess, Action<AppError>? onError = null)
    {
        if (source.IsSuccess) onSuccess(source.Value!);
        else onError?.Invoke(source.Error!);
        return source;
    }
}
