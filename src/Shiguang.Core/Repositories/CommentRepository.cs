using System.Data;
using Dapper;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface ICommentRepository
{
    Task<CommentEntity?> GetAsync(long id);
    Task<IReadOnlyList<CommentEntity>> FindAsync(Cnd cnd);
    Task<(IReadOnlyList<CommentEntity> Items, Paging Paging)> PageAsync(Cnd cnd);
    Task<long> CreateAsync(CommentEntity comment);
    Task<long> CreateAsync(CommentEntity comment, IUnitOfWork uow);
    Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns);
    Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns, IUnitOfWork uow);
}

public sealed class CommentRepository(IDbConnectionFactory factory) : ICommentRepository
{
    private const string Table = "comments";

    public async Task<CommentEntity?> GetAsync(long id)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<CommentEntity>(Table, Cnd.Create().Eq("id", id));
    }

    public async Task<IReadOnlyList<CommentEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<CommentEntity>(Table, cnd);
    }

    public async Task<(IReadOnlyList<CommentEntity> Items, Paging Paging)> PageAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.PageAsync<CommentEntity>(Table, cnd);
    }

    public async Task<long> CreateAsync(CommentEntity comment)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO comments (note_id, user_id, parent_id, reply_to_user_id, content, status, create_time)
            VALUES (@NoteId, @UserId, @ParentId, @ReplyToUserId, @Content, @Status, @CreateTime)
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<long>(sql, comment);
    }

    public async Task<long> CreateAsync(CommentEntity comment, IUnitOfWork uow)
    {
        const string sql = """
            INSERT INTO comments (note_id, user_id, parent_id, reply_to_user_id, content, status, create_time)
            VALUES (@NoteId, @UserId, @ParentId, @ReplyToUserId, @Content, @Status, @CreateTime)
            RETURNING id
            """;
        return await uow.Connection.ExecuteScalarAsync<long>(sql, comment, uow.Transaction);
    }

    public async Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns)
    {
        using var conn = factory.Open();
        await UpdateColumnsInternalAsync(conn, null, id, columns);
    }

    public async Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns, IUnitOfWork uow)
    {
        await UpdateColumnsInternalAsync(uow.Connection, uow.Transaction, id, columns);
    }

    private static async Task UpdateColumnsInternalAsync(
        IDbConnection conn, IDbTransaction? tx, long id, IReadOnlyDictionary<string, object?> columns)
    {
        var (setSql, parameters) = UserRepository.BuildSet(columns);
        parameters.Add("id", id);
        await conn.ExecuteAsync($"UPDATE comments SET {setSql} WHERE id = @id", parameters, tx);
    }
}
