namespace Shiguang.Core.Common;

/// <summary>分页参数与结果，对应 Go 端 sqls.Paging。不可变。</summary>
public sealed record Paging(int Page, int Limit, long Total)
{
    public int Offset => (NormalizedPage - 1) * Limit;
    public int NormalizedPage => Page < 1 ? 1 : Page;
    public int NormalizedLimit => Limit is <= 0 or > 100 ? 20 : Limit;

    public static Paging Of(int page, int limit, long total) => new(
        page < 1 ? 1 : page,
        limit is <= 0 or > 100 ? 20 : limit,
        total);
}

public sealed record PageResult<T>(IReadOnlyList<T> Results, Paging Paging)
{
    public static PageResult<T> Empty(Paging paging) => new(Array.Empty<T>(), paging);
}
