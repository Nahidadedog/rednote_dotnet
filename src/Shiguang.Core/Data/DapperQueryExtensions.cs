using System.Data;
using Dapper;
using Shiguang.Core.Common;

namespace Shiguang.Core.Data;

/// <summary>仓储共享的查询组合子：表名 + Cnd → 实体/列表/分页/计数。</summary>
public static class DapperQueryExtensions
{
    public static async Task<IReadOnlyList<T>> ListAsync<T>(
        this IDbConnection conn, string table, Cnd cnd, string select = "*", IDbTransaction? tx = null)
    {
        var r = CndRenderer.Render(cnd);
        var sql = $"SELECT {select} FROM {table}{r.WhereSql}{r.OrderSql}{r.LimitSql}";
        var rows = await conn.QueryAsync<T>(new CommandDefinition(sql, ToParam(r), transaction: tx));
        return rows.AsList();
    }

    public static async Task<T?> FirstOrDefaultAsync<T>(
        this IDbConnection conn, string table, Cnd cnd, string select = "*", IDbTransaction? tx = null)
    {
        var withoutPaging = cnd with { Paging = null };
        var r = CndRenderer.Render(withoutPaging);
        var sql = $"SELECT {select} FROM {table}{r.WhereSql}{r.OrderSql} LIMIT 1";
        return await conn.QueryFirstOrDefaultAsync<T>(new CommandDefinition(sql, ToParam(r), transaction: tx));
    }

    public static async Task<long> CountAsync(
        this IDbConnection conn, string table, Cnd cnd, IDbTransaction? tx = null)
    {
        var withoutOrderPaging = cnd with { Orders = Array.Empty<OrderClause>(), Paging = null };
        var r = CndRenderer.Render(withoutOrderPaging);
        var sql = $"SELECT COUNT(*) FROM {table}{r.WhereSql}";
        return await conn.ExecuteScalarAsync<long>(new CommandDefinition(sql, ToParam(r), transaction: tx));
    }

    public static async Task<(IReadOnlyList<T> Items, Paging Paging)> PageAsync<T>(
        this IDbConnection conn, string table, Cnd cnd, string select = "*", IDbTransaction? tx = null)
    {
        var pageReq = cnd.Paging ?? (1, 20);
        var total = await conn.CountAsync(table, cnd, tx);
        var items = await conn.ListAsync<T>(table, cnd, select, tx);
        return (items, Paging.Of(pageReq.Item1, pageReq.Item2, total));
    }

    private static DynamicParameters ToParam(CndRenderer.Rendered r)
    {
        var dp = new DynamicParameters();
        foreach (var (k, v) in r.Params) dp.Add(k, v);
        return dp;
    }
}
