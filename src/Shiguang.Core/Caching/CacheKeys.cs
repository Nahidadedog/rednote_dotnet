namespace Shiguang.Core.Caching;

/// <summary>统一管理 Redis 键，避免散落在业务代码中。</summary>
public static class CacheKeys
{
    // 推荐流全局 Feed（有序集合，member = noteId，score = 发布毫秒时间戳）
    public const string GlobalFeed = "shiguang:feed:global";
}
