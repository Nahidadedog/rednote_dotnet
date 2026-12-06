using Microsoft.AspNetCore.Http;
using Shiguang.Core.Caching;

namespace Shiguang.Api.Auth;

/// <summary>
/// 轻量 JWT 鉴权中间件：所有 /api 都经过（不强制登录，与 Go 版行为一致）。
/// 解析 Bearer token 成功后把 userId 写入 User 声明，供 CurrentUserAccessor 使用。
/// 额外通过 Redis 会话白名单校验 jti：登出/改密后 token 立即失效。
/// Redis 不可用时降级放行，保证可用性优先。
/// 失败时不拦截，业务端点按需返回 401 业务码。
/// </summary>
public sealed class JwtAuthMiddleware(
    RequestDelegate next,
    Core.Security.IJwtTokenService tokens,
    ICacheService cache) : IDisposable
{
    public async Task InvokeAsync(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(header))
        {
            var token = ExtractBearer(header);
            var parsed = tokens.Parse(token);
            if (parsed is { UserId: > 0 } && await IsSessionValidAsync(parsed.UserId, parsed.Jti))
            {
                var identity = new System.Security.Claims.ClaimsIdentity(
                    [
                        new System.Security.Claims.Claim("userId", parsed.UserId.ToString()),
                        new System.Security.Claims.Claim("jti", parsed.Jti)
                    ],
                    authenticationType: "jwt");
                context.User = new System.Security.Claims.ClaimsPrincipal(identity);
            }
        }
        await next(context);
    }

    private async Task<bool> IsSessionValidAsync(long userId, string jti)
    {
        try
        {
            return await cache.SessionExistsAsync(userId, jti);
        }
        catch
        {
            // Redis 异常时降级放行，避免单点故障导致全站不可用
            return true;
        }
    }

    private static string ExtractBearer(string header)
    {
        // 兼容 "Bearer xxx"，也容忍没有 Bearer 前缀的裸 token
        var space = header.IndexOf(' ');
        return space >= 0 ? header[(space + 1)..].Trim() : header.Trim();
    }

    public void Dispose() => (cache as IDisposable)?.Dispose();
}
