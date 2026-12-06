using Dapper;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface IFollowRepository
{
    Task<UserFollowEntity?> FindOneAsync(long userId, long followUserId);
    Task<IReadOnlyList<UserFollowEntity>> FindAsync(Cnd cnd);
    Task<long> CountAsync(Cnd cnd);
    Task<long> CreateAsync(UserFollowEntity follow);
    Task DeleteAsync(long id);

    /// <summary>
    /// 原子关注：插入记录（已存在则忽略）。
    /// 返回 true 表示本次是新关注；false 表示已关注过。
    /// </summary>
    Task<bool> ToggleFollowAsync(long userId, long followUserId, long createTime);

    /// <summary>
    /// 原子取消关注：删除记录。
    /// 返回 true 表示确实取消了；false 表示本来就没有关注记录。
    /// </summary>
    Task<bool> ToggleUnfollowAsync(long userId, long followUserId);
}

public sealed class FollowRepository(IDbConnectionFactory factory) : IFollowRepository
{
    private const string Table = "user_follows";

    public async Task<UserFollowEntity?> FindOneAsync(long userId, long followUserId)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserFollowEntity>(
            Table, Cnd.Create().Eq("user_id", userId).Eq("follow_user_id", followUserId));
    }

    public async Task<IReadOnlyList<UserFollowEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<UserFollowEntity>(Table, cnd);
    }

    public async Task<long> CountAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.CountAsync(Table, cnd);
    }

    public async Task<long> CreateAsync(UserFollowEntity follow)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO user_follows (user_id, follow_user_id, create_time)
            VALUES (@UserId, @FollowUserId, @CreateTime)
            ON CONFLICT (user_id, follow_user_id) DO NOTHING
            RETURNING id
            """;
        var id = await conn.ExecuteScalarAsync<long?>(sql, follow);
        return id ?? 0;
    }

    public async Task DeleteAsync(long id)
    {
        using var conn = factory.Open();
        await conn.ExecuteAsync("DELETE FROM user_follows WHERE id = @id", new { id });
    }

    public async Task<bool> ToggleFollowAsync(long userId, long followUserId, long createTime)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string insertSql = """
                INSERT INTO user_follows (user_id, follow_user_id, create_time)
                VALUES (@userId, @followUserId, @createTime)
                ON CONFLICT (user_id, follow_user_id) DO NOTHING
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(insertSql,
                new { userId, followUserId, createTime }, tx);
            if (id is null or 0)
            {
                tx.Rollback();
                return false;
            }

            tx.Commit();
            return true;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public async Task<bool> ToggleUnfollowAsync(long userId, long followUserId)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string deleteSql = """
                DELETE FROM user_follows
                WHERE user_id = @userId AND follow_user_id = @followUserId
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(deleteSql,
                new { userId, followUserId }, tx);
            if (id is null)
            {
                tx.Rollback();
                return false;
            }

            tx.Commit();
            return true;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
