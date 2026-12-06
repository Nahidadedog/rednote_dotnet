using Dapper;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface IFavoriteRepository
{
    Task<FavoriteEntity?> GetAsync(long id);
    Task<FavoriteEntity?> FindOneAsync(long userId, long noteId);
    Task<IReadOnlyList<FavoriteEntity>> FindAsync(Cnd cnd);
    Task<(IReadOnlyList<FavoriteEntity> Items, Paging Paging)> PageAsync(Cnd cnd);
    Task<long> CountAsync(Cnd cnd);
    Task<long> CreateAsync(FavoriteEntity favorite);
    Task DeleteAsync(long id);

    /// <summary>
    /// 原子收藏：插入记录（已存在则忽略）并自增 notes.favorite_count。
    /// 返回 true 表示本次是新收藏；false 表示已收藏过，未修改计数。
    /// </summary>
    Task<bool> ToggleFavoriteAsync(long userId, long noteId, long createTime);

    /// <summary>
    /// 原子取消收藏：删除记录并递减 notes.favorite_count。
    /// 返回 true 表示确实取消了；false 表示本来就没有收藏记录。
    /// </summary>
    Task<bool> ToggleUnfavoriteAsync(long userId, long noteId);
}

public sealed class FavoriteRepository(IDbConnectionFactory factory) : IFavoriteRepository
{
    private const string Table = "favorites";

    public async Task<FavoriteEntity?> GetAsync(long id)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<FavoriteEntity>(Table, Cnd.Create().Eq("id", id));
    }

    public async Task<FavoriteEntity?> FindOneAsync(long userId, long noteId)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<FavoriteEntity>(
            Table, Cnd.Create().Eq("user_id", userId).Eq("note_id", noteId));
    }

    public async Task<IReadOnlyList<FavoriteEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<FavoriteEntity>(Table, cnd);
    }

    public async Task<(IReadOnlyList<FavoriteEntity> Items, Paging Paging)> PageAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.PageAsync<FavoriteEntity>(Table, cnd);
    }

    public async Task<long> CountAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.CountAsync(Table, cnd);
    }

    public async Task<long> CreateAsync(FavoriteEntity favorite)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO favorites (user_id, note_id, create_time)
            VALUES (@UserId, @NoteId, @CreateTime)
            ON CONFLICT (user_id, note_id) DO NOTHING
            RETURNING id
            """;
        var id = await conn.ExecuteScalarAsync<long?>(sql, favorite);
        return id ?? 0;
    }

    public async Task DeleteAsync(long id)
    {
        using var conn = factory.Open();
        await conn.ExecuteAsync("DELETE FROM favorites WHERE id = @id", new { id });
    }

    public async Task<bool> ToggleFavoriteAsync(long userId, long noteId, long createTime)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string insertSql = """
                INSERT INTO favorites (user_id, note_id, create_time)
                VALUES (@userId, @noteId, @createTime)
                ON CONFLICT (user_id, note_id) DO NOTHING
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(insertSql, new { userId, noteId, createTime }, tx);
            if (id is null or 0)
            {
                tx.Rollback();
                return false;
            }

            await conn.ExecuteAsync(
                "UPDATE notes SET favorite_count = favorite_count + 1 WHERE id = @noteId",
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

    public async Task<bool> ToggleUnfavoriteAsync(long userId, long noteId)
    {
        using var conn = factory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            const string deleteSql = """
                DELETE FROM favorites
                WHERE user_id = @userId AND note_id = @noteId
                RETURNING id
                """;
            var id = await conn.ExecuteScalarAsync<long?>(deleteSql, new { userId, noteId }, tx);
            if (id is null)
            {
                tx.Rollback();
                return false;
            }

            await conn.ExecuteAsync(
                "UPDATE notes SET favorite_count = favorite_count - 1 WHERE id = @noteId",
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
