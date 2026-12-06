namespace Shiguang.Core.Functional;

/// <summary>
/// Option 单子，显式表达“可能不存在”，替代 null 传播。值类型不可变。
/// </summary>
public readonly struct Option<T> where T : class
{
    private readonly T? _value;

    public bool HasValue => _value is not null;
    public T Value => _value ?? throw new InvalidOperationException("Option is empty.");

    private Option(T? value) => _value = value;

    public static Option<T> Some(T value) => new(value ?? throw new ArgumentNullException(nameof(value)));
    public static Option<T> None() => new(null);

    /// <summary>从可空引用安全提升。</summary>
    public static Option<T> From(T? value) => value is null ? None() : Some(value);

    public TOut Match<TOut>(Func<T, TOut> some, Func<TOut> none) =>
        _value is not null ? some(_value) : none();

    public Option<TOut> Select<TOut>(Func<T, TOut> mapper) where TOut : class =>
        _value is not null ? Option<TOut>.From(mapper(_value)) : Option<TOut>.None();

    public Option<TOut> SelectMany<TOut>(Func<T, Option<TOut>> binder) where TOut : class =>
        _value is not null ? binder(_value) : Option<TOut>.None();

    /// <summary>取值或默认值。</summary>
    public T OrElse(T fallback) => _value ?? fallback;

    public T? OrNull() => _value;
}

public static class OptionExtensions
{
    public static Option<T> ToOption<T>(this T? value) where T : class => Option<T>.From(value);
}
