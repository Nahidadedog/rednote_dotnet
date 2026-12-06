using Dapper;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface ILikeRepository
{
    Task<UserLikeEntity?> GetAsync(long id);
    Task<UserLikeEntity?> FindOneAsync(long userId, long noteId);
    Task<IReadOnlyList<UserLikeEntity>> FindAsync(Cnd cnd);
    Task<(IReadOnlyList<UserLikeEntity> Items, Paging Paging)> PageAsync(Cnd cnd);
    Task<long> CountAsync(Cnd cnd);
    Task<long> CreateAsync(UserLikeEntity like);
    Task DeleteAsync(long id);

    /// <summary>
    /// 原子点赞：插入记录（已存在则忽略）并自增 notes.like_count。
    /// 返回 true 表示本次是新点赞；false 表示已点过赞，未修改计数。
    /// </summary>
    Task<bool> ToggleLikeAsync(long userId, long noteId, long createTime);

    /// <summary>
    /// 原子取消点赞：删除记录并递减 notes.like_count。
    /// 返回 true 表示确实取消了；false 表示本来就没有点赞记录。
    /// </summary>
    Task<bool> ToggleUnlikeAsync(long userId, long noteId);
}

public sealed class LikeRepository(IDbConnectionFactory factory) : ILikeRepository
{
    private const string Table = "user_likes";

    public async Task<UserLikeEntity?> GetAsync(long id)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserLikeEntity>(Table, Cnd.Create().Eq("id", id));
    }

    public async Task<UserLikeEntity?> FindOneAsync(long userId, long noteId)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserLikeEntity>(
            Table, Cnd.Create().Eq("user_id", userId).Eq("note_id", noteId));
    }

    public async Task<IReadOnlyList<UserLikeEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<UserLikeEntity>(Table, cnd);
    }

    public async Task<(IReadOnlyList<UserLikeEntity> Items, Paging Paging)> PageAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.PageAsync<UserLikeEntity>(Table, cnd);
    }

    public async Task<long> CountAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.CountAsync(Table, cnd);
    }

    public async Task<long> CreateAsync(UserLikeEntity like)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO user_likes (user_id, note_id, create_time)
            VALUES (@UserId, @NoteId, @CreateTime)
            ON CONFLICT (user_id, note_id) DO NOTHING
            RETURNING id
            """;
        var id = await conn.ExecuteScalarAsync<long?>(sql, like);
        return id ?? 0;
    }

    public async Task DeleteAsync(long id)
    {
        using var conn = factory.Open();
        await conn.ExecuteAsync("DELETE FROM user_likes WHERE id = @id", new { id });
    }

    public async Task<bool> ToggleLikeAsync(long userId, long noteId, long createTime)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string insertSql = """
                INSERT INTO user_likes (user_id, note_id, create_time)
                VALUES (@userId, @noteId, @createTime)
                ON CONFLICT (user_id, note_id) DO NOTHING
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(insertSql, new { userId, noteId, createTime }, tx);
            if (id is null or 0)
            {
                // 已经点过赞，不需要再自增计数
                tx.Rollback();
                return false;
            }

            await conn.ExecuteAsync(
                "UPDATE notes SET like_count = like_count + 1 WHERE id = @noteId",
                new { noteId }, tx);

            tx.Commit();
            return true;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public async Task<bool> ToggleUnlikeAsync(long userId, long noteId)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string deleteSql = """
                DELETE FROM user_likes
                WHERE user_id = @userId AND note_id = @noteId
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(deleteSql, new { userId, noteId }, tx);
            if (id is null)
            {
                // 本来就没点赞，不需要再递减计数
                tx.Rollback();
                return false;
            }

            await conn.ExecuteAsync(
                "UPDATE notes SET like_count = like_count - 1 WHERE id = @noteId",
                new { noteId }, tx);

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
