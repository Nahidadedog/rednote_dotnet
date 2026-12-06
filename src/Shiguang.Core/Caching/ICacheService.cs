namespace Shiguang.Core.Caching;

/// <summary>
/// 缓存抽象：所有方法容错——Redis 不可用时返回默认值/降级，不阻断主业务。
/// 只保留两类有明确收益的缓存：全局 Feed 有序集合与 JWT 会话白名单；
/// 计数、资料等数据随行查询即可获得，缓存它们只会增加往返且引入一致性风险。
/// </summary>
public interface ICacheService
{
    /// <summary>Redis 是否连接成功。不可用时应跳过预热等非必要写操作。</summary>
    bool IsAvailable { get; }

    Task RemoveAsync(string key);

    // Feed：有序集合，score 用发布毫秒时间戳实现"最新优先"
    Task<IReadOnlyList<long>> ZGetLatestAsync(string key, int offset, int limit);
    Task ZAddAsync(string key, long noteId, long score);
    Task ZRemoveAsync(string key, long noteId);
    Task<long> ZCountAsync(string key);

    // JWT 会话（白名单）
    Task SetSessionAsync(long userId, string jti, TimeSpan ttl);
    Task<bool> SessionExistsAsync(long userId, string jti);
}
