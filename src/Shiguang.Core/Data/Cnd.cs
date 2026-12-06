using System.Text;

namespace Shiguang.Core.Data;

/// <summary>
/// 不可变查询条件构造器（对应 Go 端 sqls.Cnd）。每个 With 方法返回新实例。
/// 仅生成 WHERE / ORDER BY / LIMIT-OFFSET 片段，表名与字段由仓储提供，值全部参数化，杜绝 SQL 注入。
/// 参数名在构造期即确定且全局唯一（@w0、@w1、IN 展开为 @wN_0..），Clause 自带名值对，渲染零歧义。
/// </summary>
public sealed record Cnd
{
    public IReadOnlyList<Clause> Wheres { get; init; } = Array.Empty<Clause>();
    public IReadOnlyList<OrderClause> Orders { get; init; } = Array.Empty<OrderClause>();
    public (int Page, int Limit)? Paging { get; init; }

    public static Cnd Create() => new();

    /// <summary>已分配的标量参数总数，用作下一个参数的全局唯一序号。</summary>
    private int Counter => Wheres.Sum(c => c.Params.Count);

    public Cnd Eq(string column, object? value)
    {
        var name = $"w{Counter}";
        return AppendWhere(new Clause($"{column} = @{name}", new[] { new SqlParam(name, value) }));
    }

    public Cnd NotEq(string column, object? value)
    {
        var name = $"w{Counter}";
        return AppendWhere(new Clause($"{column} <> @{name}", new[] { new SqlParam(name, value) }));
    }

    public Cnd Gt(string column, object? value)
    {
        var name = $"w{Counter}";
        return AppendWhere(new Clause($"{column} > @{name}", new[] { new SqlParam(name, value) }));
    }

    public Cnd Lt(string column, object? value)
    {
        var name = $"w{Counter}";
        return AppendWhere(new Clause($"{column} < @{name}", new[] { new SqlParam(name, value) }));
    }

    public Cnd Like(string column, string value)
    {
        var name = $"w{Counter}";
        return AppendWhere(new Clause($"{column} ILIKE @{name}",
            new[] { new SqlParam(name, $"%{value}%") }));
    }

    public Cnd In<T>(string column, IReadOnlyCollection<T> values)
    {
        if (values.Count == 0)
            // 永假：IN 空集合在 SQL 中非法，用 1=0 表达空结果（无参数）
            return AppendWhere(new Clause("1 = 0", Array.Empty<SqlParam>()));

        var baseIdx = Counter;
        var names = new List<string>();
        var ps = new List<SqlParam>();
        var i = 0;
        foreach (var v in values)
        {
            var name = $"w{baseIdx}_{i}";
            names.Add("@" + name);
            ps.Add(new SqlParam(name, v));
            i++;
        }
        return AppendWhere(new Clause($"{column} IN ({string.Join(", ", names)})", ps));
    }

    /// <summary>原始片段，占位符用 @p0..@pN 并由 args 按序提供（仅仓储内部可控场景使用）。</summary>
    public Cnd RawWhere(string sql, params object?[] args)
    {
        var start = Counter;
        var fragment = sql;
        var ps = new List<SqlParam>();
        for (var i = 0; i < args.Length; i++)
        {
            var name = $"w{start + i}";
            fragment = fragment.Replace($"@p{i}", "@" + name);
            ps.Add(new SqlParam(name, args[i]));
        }
        return AppendWhere(new Clause(fragment, ps));
    }

    public Cnd Asc(string column) =>
        this with { Orders = Orders.Append(new OrderClause(column, false)).ToArray() };

    public Cnd Desc(string column) =>
        this with { Orders = Orders.Append(new OrderClause(column, true)).ToArray() };

    public Cnd Page(int page, int limit) => this with
    {
        Paging = (page < 1 ? 1 : page, limit is <= 0 or > 100 ? 20 : limit)
    };

    private Cnd AppendWhere(Clause clause) => this with { Wheres = Wheres.Append(clause).ToArray() };
}

public sealed record SqlParam(string Name, object? Value);

public sealed record Clause(string Sql, IReadOnlyList<SqlParam> Params);

public sealed record OrderClause(string Column, bool Desc);

/// <summary>把 Cnd 渲染为 SQL 片段与参数字典。纯函数。</summary>
public static class CndRenderer
{
    public sealed record Rendered(
        string WhereSql, string OrderSql, string LimitSql,
        IReadOnlyDictionary<string, object?> Params, int Offset, int Limit);

    public static Rendered Render(Cnd cnd)
    {
        var whereSql = cnd.Wheres.Count == 0
            ? string.Empty
            : " WHERE " + string.Join(" AND ", cnd.Wheres.Select(c => c.Sql));

        var orderSql = cnd.Orders.Count == 0
            ? string.Empty
            : " ORDER BY " + string.Join(", ",
                cnd.Orders.Select(o => o.Column + (o.Desc ? " DESC" : string.Empty)));

        var parameters = new Dictionary<string, object?>();
        foreach (var clause in cnd.Wheres)
            foreach (var p in clause.Params)
                parameters[p.Name] = p.Value;

        var (offset, limit) = (0, 0);
        var limitSql = string.Empty;
        if (cnd.Paging is (int page, int lim))
        {
            offset = (page - 1) * lim;
            limit = lim;
            limitSql = " LIMIT @limit OFFSET @offset";
            parameters["limit"] = limit;
            parameters["offset"] = offset;
        }

        return new Rendered(whereSql, orderSql, limitSql, parameters, offset, limit);
    }
}
