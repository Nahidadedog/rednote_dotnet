namespace Shiguang.Core.Search;

/// <summary>ES 笔记索引文档。仅包含检索需要的字段，正文数据仍以 PostgreSQL 为准。</summary>
public sealed record NoteSearchDocument
{
    public long Id { get; init; }
    public long UserId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string[] Tags { get; init; } = [];
    public int Status { get; init; }
    public long CreateTime { get; init; }
}

public sealed record SearchResult(bool Available, IReadOnlyList<long> Ids, long Total)
{
    public static SearchResult Unavailable { get; } = new(false, Array.Empty<long>(), 0);
}

public interface INoteSearchService
{
    Task EnsureIndexAsync();
    Task IndexAsync(NoteSearchDocument doc);
    Task UpdateDeletedAsync(long noteId);
    Task RemoveAsync(long noteId);

    /// <summary>全文检索，返回按时间倒序的笔记 id 与总命中数；ES 不可用时返回 Available=false，调用方回退 DB。</summary>
    Task<SearchResult> SearchIdsAsync(string keyword, int page, int limit);
}
