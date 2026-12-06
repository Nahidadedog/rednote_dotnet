using System.Data;
using Dapper;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface INoteRepository
{
    Task<NoteEntity?> GetAsync(long id);
    Task<IReadOnlyList<NoteEntity>> FindAsync(Cnd cnd);
    Task<(IReadOnlyList<NoteEntity> Items, Paging Paging)> PageAsync(Cnd cnd);
    Task<IReadOnlyList<NoteEntity>> FindByIdsAsync(IReadOnlyCollection<long> ids);
    Task<long> CreateAsync(NoteEntity note);
    Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns);
    Task IncrColumnAsync(long id, string column, long delta);
    Task IncrColumnAsync(long id, string column, long delta, IUnitOfWork uow);
    Task<long> CountAsync(Cnd cnd);
}

public sealed class NoteRepository(IDbConnectionFactory factory) : INoteRepository
{
    private const string Table = "notes";

    public async Task<NoteEntity?> GetAsync(long id)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<NoteEntity>(Table, Cnd.Create().Eq("id", id));
    }

    public async Task<IReadOnlyList<NoteEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<NoteEntity>(Table, cnd);
    }

    public async Task<(IReadOnlyList<NoteEntity> Items, Paging Paging)> PageAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.PageAsync<NoteEntity>(Table, cnd);
    }

    public async Task<IReadOnlyList<NoteEntity>> FindByIdsAsync(IReadOnlyCollection<long> ids)
    {
        if (ids.Count == 0) return Array.Empty<NoteEntity>();
        using var conn = factory.Open();
        return await conn.ListAsync<NoteEntity>(
            Table, Cnd.Create().Eq("status", EntityStatus.Ok).In("id", ids).Desc("id"));
    }

    public async Task<long> CreateAsync(NoteEntity note)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO notes (user_id, title, content, images, tags, like_count, favorite_count,
                               comment_count, status, create_time, update_time)
            VALUES (@UserId, @Title, @Content, @Images::jsonb, @Tags::jsonb, @LikeCount, @FavoriteCount,
                    @CommentCount, @Status, @CreateTime, @UpdateTime)
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<long>(sql, note);
    }

    public async Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns)
    {
        using var conn = factory.Open();
        var (setSql, parameters) = UserRepository.BuildSet(columns);
        parameters.Add("id", id);
        await conn.ExecuteAsync($"UPDATE notes SET {setSql} WHERE id = @id", parameters);
    }

    public async Task IncrColumnAsync(long id, string column, long delta)
    {
        using var conn = factory.Open();
        await IncrColumnInternalAsync(conn, null, id, column, delta);
    }

    public async Task IncrColumnAsync(long id, string column, long delta, IUnitOfWork uow)
    {
        await IncrColumnInternalAsync(uow.Connection, uow.Transaction, id, column, delta);
    }

    private static async Task IncrColumnInternalAsync(
        IDbConnection conn, IDbTransaction? tx, long id, string column, long delta)
    {
        // 列名为白名单受控值（来自服务层常量），数值参数化
        var safe = column switch
        {
            "like_count" or "favorite_count" or "comment_count" => column,
            _ => throw new ArgumentException("非法计数字段", nameof(column))
        };
        await conn.ExecuteAsync(
            $"UPDATE notes SET {safe} = {safe} + @delta WHERE id = @id",
            new { id, delta }, tx);
    }

    public async Task<long> CountAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.CountAsync(Table, cnd);
    }
}
