using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Shiguang.Core.Configuration;

namespace Shiguang.Core.Security;

public sealed record TokenUser(long UserId, string Jti);

/// <summary>JWT 生成与解析，对应 Go 端 pkg/token。无状态纯计算（密钥来自配置注入）。</summary>
public interface IJwtTokenService
{
    string Generate(long userId);
    TokenUser? Parse(string? token);
}

public sealed class JwtTokenService(IOptions<AppSettings> options) : IJwtTokenService
{
    private const int ExpireDays = 30;
    private readonly byte[] _key = Encoding.UTF8.GetBytes(options.Value.JwtSecret);

    public string Generate(long userId)
    {
        var jti = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(_key), SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            claims:
            [
                new Claim("userId", userId.ToString()),
                new Claim("jti", jti)
            ],
            notBefore: now,
            expires: now.AddDays(ExpireDays),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    public TokenUser? Parse(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        try
        {
            var parameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(_key),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            };

            var principal = new JwtSecurityTokenHandler()
                .ValidateToken(token, parameters, out var validated);

            if (validated is not JwtSecurityToken jwt ||
                !jwt.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
                return null;

            var rawUserId = principal.FindFirst("userId")?.Value;
            if (!long.TryParse(rawUserId, out var id)) return null;

            var jti = principal.FindFirst("jti")?.Value ?? string.Empty;
            return string.IsNullOrEmpty(jti) ? null : new TokenUser(id, jti);
        }
        catch
        {
            return null;
        }
    }
}
