using System.Data;
using Dapper;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Repositories;

public interface IUserRepository
{
    Task<UserEntity?> GetAsync(long id);
    Task<UserEntity?> FindByUsernameAsync(string username);
    Task<UserEntity?> FindOneAsync(Cnd cnd);
    Task<IReadOnlyList<UserEntity>> FindAsync(Cnd cnd);
    Task<long> CreateAsync(UserEntity user);
    Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns);

    /// <summary>按 id 批量取，返回字典，供响应组装避免 N+1。</summary>
    Task<IReadOnlyDictionary<long, UserEntity>> GetByIdsAsync(IReadOnlyCollection<long> ids);
}

public sealed class UserRepository(IDbConnectionFactory factory) : IUserRepository
{
    private const string Table = "users";

    public async Task<UserEntity?> GetAsync(long id)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserEntity>(
            Table, Cnd.Create().Eq("id", id));
    }

    public async Task<UserEntity?> FindByUsernameAsync(string username)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserEntity>(
            Table, Cnd.Create().Eq("username", username));
    }

    public async Task<UserEntity?> FindOneAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.FirstOrDefaultAsync<UserEntity>(Table, cnd);
    }

    public async Task<IReadOnlyList<UserEntity>> FindAsync(Cnd cnd)
    {
        using var conn = factory.Open();
        return await conn.ListAsync<UserEntity>(Table, cnd);
    }

    public async Task<long> CreateAsync(UserEntity user)
    {
        using var conn = factory.Open();
        const string sql = """
            INSERT INTO users (username, nickname, avatar, bio, gender, password, status, create_time, update_time)
            VALUES (@Username, @Nickname, @Avatar, @Bio, @Gender, @Password, @Status, @CreateTime, @UpdateTime)
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<long>(sql, user);
    }

    public async Task UpdateColumnsAsync(long id, IReadOnlyDictionary<string, object?> columns)
    {
        using var conn = factory.Open();
        var (setSql, parameters) = BuildSet(columns);
        parameters.Add("id", id);
        await conn.ExecuteAsync(
            $"UPDATE users SET {setSql} WHERE id = @id", parameters);
    }

    public async Task<IReadOnlyDictionary<long, UserEntity>> GetByIdsAsync(IReadOnlyCollection<long> ids)
    {
        if (ids.Count == 0) return new Dictionary<long, UserEntity>();
        using var conn = factory.Open();
        var list = await conn.ListAsync<UserEntity>(Table, Cnd.Create().In("id", ids));
        return list.ToDictionary(u => u.Id);
    }

    internal static (string Sql, DynamicParameters Parameters) BuildSet(
        IReadOnlyDictionary<string, object?> columns)
    {
        var dp = new DynamicParameters();
        var assignments = columns.Keys.Select((col, i) =>
        {
            dp.Add($"c{i}", columns[col]);
            return $"{col} = @c{i}";
        });
        return (string.Join(", ", assignments), dp);
    }
}
