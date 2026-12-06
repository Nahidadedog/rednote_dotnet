using Shiguang.Core.Caching;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;
using Shiguang.Core.Security;

namespace Shiguang.Core.Services;

public interface IUserService
{
    Task<Result<AuthResult>> SignUpAsync(string username, string nickname, string password);
    Task<Result<AuthResult>> SignInAsync(string username, string password);
    Task<UserEntity?> GetAsync(long id);
    Task<UserEntity?> GetByUsernameAsync(string username);
    Task<Result<UserDto>> UpdateProfileAsync(long userId, string nickname, string avatar, string bio, int gender);
    Task<IReadOnlyDictionary<long, UserEntity>> GetByIdsAsync(IReadOnlyCollection<long> ids);
}

public sealed class UserService(
    IUserRepository users,
    IJwtTokenService tokens,
    IClock clock,
    ICacheService cache) : IUserService
{
    private static readonly TimeSpan SessionTtl = TimeSpan.FromDays(30);
    public async Task<Result<AuthResult>> SignUpAsync(string username, string nickname, string password)
    {
        var name = Text.Trim(username);
        var nick = Text.Trim(nickname);

        if (name.Length is < 3 or > 32)
            return AppErrors.Params("用户名长度需在 3-32 之间");
        if (password.Length < 6)
            return AppErrors.Params("密码长度至少 6 位");
        if (await users.FindByUsernameAsync(name) is not null)
            return AppErrors.Params("用户名已存在");

        var now = clock.EpochMillis();
        var entity = new UserEntity
        {
            Username = name,
            Nickname = string.IsNullOrEmpty(nick) ? name : nick,
            Password = PasswordHasher.Hash(password),
            CreateTime = now,
            UpdateTime = now,
        };
        entity.Id = await users.CreateAsync(entity);

        var token = tokens.Generate(entity.Id);
        await SaveSessionAsync(entity.Id, token);
        return new AuthResult(token, UserDto.From(entity));
    }

    public async Task<Result<AuthResult>> SignInAsync(string username, string password)
    {
        var user = await users.FindByUsernameAsync(Text.Trim(username));
        if (user is null || !PasswordHasher.Verify(password, user.Password))
            return AppErrors.Params("用户名或密码错误");

        var token = tokens.Generate(user.Id);
        await SaveSessionAsync(user.Id, token);
        return new AuthResult(token, UserDto.From(user));
    }

    private async Task SaveSessionAsync(long userId, string token)
    {
        var parsed = tokens.Parse(token);
        if (parsed is null) return;
        await cache.SetSessionAsync(userId, parsed.Jti, SessionTtl);
    }

    public async Task<UserEntity?> GetAsync(long id)
    {
        if (id <= 0) return null;
        return await users.GetAsync(id);
    }

    public Task<UserEntity?> GetByUsernameAsync(string username) =>
        users.FindByUsernameAsync(username);

    public async Task<Result<UserDto>> UpdateProfileAsync(
        long userId, string nickname, string avatar, string bio, int gender)
    {
        var columns = new Dictionary<string, object?>
        {
            ["nickname"] = Text.Trim(nickname),
            ["avatar"] = avatar ?? string.Empty,
            ["bio"] = Text.Trim(bio),
            ["gender"] = gender,
            ["update_time"] = clock.EpochMillis(),
        };
        await users.UpdateColumnsAsync(userId, columns);

        var updated = await users.GetAsync(userId);
        return updated is null
            ? AppErrors.NotFound("用户不存在")
            : Result<UserDto>.Ok(UserDto.From(updated));
    }

    public Task<IReadOnlyDictionary<long, UserEntity>> GetByIdsAsync(IReadOnlyCollection<long> ids) =>
        users.GetByIdsAsync(ids);
}
