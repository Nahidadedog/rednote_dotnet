using System.Security.Claims;
using Shiguang.Core.Domain;
using Shiguang.Core.Services;

namespace Shiguang.Api.Auth;

/// <summary>按请求从 JWT 声明解析 userId 并加载用户实体（对应 Go middleware 注入 currentUser）。</summary>
public interface ICurrentUserAccessor
{
    long? UserId { get; }
    bool IsAuthenticated { get; }
    string? Jti { get; }
    Task<UserEntity?> GetAsync();
}

public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor, IUserService userService)
    : ICurrentUserAccessor
{
    private UserEntity? _cached;
    private bool _resolved;

    public long? UserId
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.User.FindFirst("userId")?.Value;
            return long.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Jti => httpContextAccessor.HttpContext?.User.FindFirst("jti")?.Value;

    public bool IsAuthenticated => UserId is > 0;

    public async Task<UserEntity?> GetAsync()
    {
        if (_resolved) return _cached;
        _resolved = true;
        if (UserId is { } id && id > 0)
            _cached = await userService.GetAsync(id);
        return _cached;
    }
}
