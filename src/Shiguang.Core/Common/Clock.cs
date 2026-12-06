using System.Globalization;

namespace Shiguang.Core.Common;

/// <summary>
/// 时钟抽象（函数式风格：把不纯的 DateTime.Now 收敛到一个可替换依赖）。
/// </summary>
public interface IClock
{
    long EpochMillis();
    DateTime UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
    public long EpochMillis() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

/// <summary>字符串纯函数工具。</summary>
public static class Text
{
    public static string Trim(string? value) => value?.Trim() ?? string.Empty;

    public static int RuneCount(string value)
    {
        // 与 Go len([]rune(s)) 等价：按 Unicode 标量计数
        var count = 0;
        var enumerator = StringInfo.GetTextElementEnumerator(value);
        while (enumerator.MoveNext()) count++;
        return count;
    }
}

/// <summary>JSON 纯函数序列化（camelCase，与前端契约一致）。</summary>
public static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never,
    };

    public static string Stringify<T>(T value) =>
        System.Text.Json.JsonSerializer.Serialize(value, Options);

    public static T? Parse<T>(string? raw) =>
        string.IsNullOrEmpty(raw)
            ? default
            : System.Text.Json.JsonSerializer.Deserialize<T>(raw, Options);

    public static IReadOnlyList<string> ParseStringArray(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? Array.Empty<string>()
            : (System.Text.Json.JsonSerializer.Deserialize<string[]>(raw) ?? Array.Empty<string>());
}
