using System.Data;
using Npgsql;
using Shiguang.Core.Configuration;

namespace Shiguang.Core.Data;

/// <summary>连接工厂：每次操作借出一个连接，由 using 管理释放，底层走 Npgsql 连接池。</summary>
public interface IDbConnectionFactory
{
    IDbConnection Open();
    string ConnectionString { get; }
}

/// <summary>
/// 工作单元：一次业务边界内共享同一个数据库连接和事务。
/// 用于需要跨多个仓储保持原子性的场景。
/// </summary>
public interface IUnitOfWork : IAsyncDisposable
{
    IDbConnection Connection { get; }
    IDbTransaction Transaction { get; }
    void Commit();
    void Rollback();
}

public sealed class NpgsqlConnectionFactory(DatabaseSettings settings) : IDbConnectionFactory
{
    public string ConnectionString { get; } = settings.ToConnectionString();

    public IDbConnection Open()
    {
        var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();
        return conn;
    }
}

/// <summary>Npgsql 工作单元实现。</summary>
public sealed class NpgsqlUnitOfWork : IUnitOfWork
{
    public IDbConnection Connection { get; }
    public IDbTransaction Transaction { get; }

    public NpgsqlUnitOfWork(IDbConnectionFactory factory)
    {
        Connection = factory.Open();
        Transaction = Connection.BeginTransaction();
    }

    public void Commit() => Transaction.Commit();
    public void Rollback() => Transaction.Rollback();

    public ValueTask DisposeAsync()
    {
        Transaction.Dispose();
        Connection.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal static class DapperSnakeCase
{
    /// <summary>
    /// 让 Dapper 把数据库列 create_time 匹配到属性 CreateTime（蛇形 → 帕斯卡）。
    /// 一次性全局生效。
    /// </summary>
    public static void Configure()
    {
        Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
    }
}
