using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shiguang.Core.Configuration;
using StackExchange.Redis;

namespace Shiguang.Core.Caching;

/// <summary>
/// 基于 StackExchange.Redis 的缓存实现。
/// 设计原则：缓存只做加速，任何 Redis 异常都被吞掉并降级走数据库，保证可用性优先。
/// </summary>
public sealed class RedisCacheService : ICacheService, IAsyncDisposable
{
    private readonly ILogger<RedisCacheService> _logger;
    private readonly ConnectionMultiplexer? _redis;
    private readonly IDatabase? _db;

    public RedisCacheService(IOptions<AppSettings> settings, ILogger<RedisCacheService> logger)
    {
        _logger = logger;
        try
        {
            _redis = ConnectionMultiplexer.Connect(settings.Value.Redis.ToConnectionString());
            // 关键修复：连接串里 abortConnect=false 时 Connect 是惰性的，不会抛异常。
            // 必须真正 PING 一次才能确认 Redis 可用，否则会误报“连接成功”，
            // 而实际上 JWT 会话白名单会静默失效（登出后旧 token 仍可用）。
            _redis.GetDatabase().Ping();
            _db = _redis.GetDatabase(settings.Value.Redis.Database);
            logger.LogInformation("Redis 已连接并验证通过 {Host}:{Port}",
                settings.Value.Redis.Host, settings.Value.Redis.Port);
        }
        catch (Exception ex)
        {
            // 不抛：允许在无 Redis 时以降级模式启动，但必须把后果明确暴露出来
            _redis?.Dispose();
            _redis = null;
            _db = null;
            logger.LogWarning(
                "Redis 不可用，已降级为无缓存模式：缓存/Feed 将回落数据库；" +
                "且 JWT 会话白名单失效——登出后旧 token 在过期前仍然有效。原因：{Message}",
                ex.Message);
        }
    }

    public bool IsAvailable => _db is not null;

    private async Task<T> SafeAsync<T>(Func<Task<T>> action, T fallback)
    {
        if (!IsAvailable) return fallback;
        try { return await action(); }
        catch (Exception ex)
        {
            _logger.LogDebug("Redis 操作失败，已降级：{Message}", ex.Message);
            return fallback;
        }
    }

    private Task SafeAsync(Func<Task> action) =>
        !IsAvailable ? Task.CompletedTask : SafeAsyncInner(action);

    private async Task SafeAsyncInner(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { _logger.LogDebug("Redis 操作失败，已降级：{Message}", ex.Message); }
    }

    public Task RemoveAsync(string key) =>
        SafeAsync(() => _db!.KeyDeleteAsync(key));

    // ---------- Feed 有序集合 ----------

    public Task<IReadOnlyList<long>> ZGetLatestAsync(string key, int offset, int limit) =>
        SafeAsync<IReadOnlyList<long>>(async () =>
        {
            var values = await _db!.SortedSetRangeByRankAsync(key, offset, offset + limit - 1, Order.Descending);
            return values.Select(v => (long)v).ToArray();
        }, Array.Empty<long>());

    public Task ZAddAsync(string key, long noteId, long score) =>
        SafeAsync(() => _db!.SortedSetAddAsync(key, noteId, score));

    public Task ZRemoveAsync(string key, long noteId) =>
        SafeAsync(() => _db!.SortedSetRemoveAsync(key, noteId));

    public Task<long> ZCountAsync(string key) =>
        SafeAsync(async () => await _db!.SortedSetLengthAsync(key), 0L);

    // ---------- JWT 会话白名单 ----------

    public Task SetSessionAsync(long userId, string jti, TimeSpan ttl) =>
        SafeAsync(() => _db!.StringSetAsync(SessionKey(userId, jti), "1", ttl));

    public Task<bool> SessionExistsAsync(long userId, string jti) =>
        SafeAsync(async () => await _db!.KeyExistsAsync(SessionKey(userId, jti)), true);
    // 降级策略：Redis 不可用时默认会话有效（不把人挡在外面）

    public static string SessionKey(long userId, string jti) => $"shiguang:session:{userId}:{jti}";

    public ValueTask DisposeAsync()
    {
        _redis?.Dispose();
        return ValueTask.CompletedTask;
    }
}
