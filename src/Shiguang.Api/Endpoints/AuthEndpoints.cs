using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shiguang.Api.Auth;
using Shiguang.Api.Contracts;
using Shiguang.Core.Caching;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Services;

namespace Shiguang.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapPost("/register", Register);
        app.MapPost("/login", Login);
        app.MapPost("/logout", Logout);
        app.MapGet("/user/info", UserInfo);
        app.MapPost("/user/update", UserUpdate);
        app.MapGet("/user/profile/{id:long}", UserProfile);
    }

    private static async Task<IResult> Register(RegisterReq req, IUserService users) =>
        Results.Ok((await users.SignUpAsync(req.Username, req.Nickname, req.Password)).ToResponse());

    private static async Task<IResult> Login(LoginReq req, IUserService users) =>
        Results.Ok((await users.SignInAsync(req.Username, req.Password)).ToResponse());

    private static async Task<IResult> Logout(ICurrentUserAccessor current, ICacheService cache)
    {
        var userId = current.UserId;
        var jti = current.Jti;
        if (userId is > 0 && !string.IsNullOrEmpty(jti))
            await cache.RemoveAsync(RedisCacheService.SessionKey(userId.Value, jti));

        return Results.Ok(ApiResponse.Ok());
    }

    private static async Task<IResult> UserInfo(ICurrentUserAccessor current)
    {
        var user = await current.GetAsync();
        return user is null
            ? Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()))
            : Results.Ok(ApiResponse.Ok(UserDto.From(user)));
    }

    private static async Task<IResult> UserUpdate(
        UpdateProfileReq req, ICurrentUserAccessor current, IUserService users)
    {
        var userId = current.UserId;
        if (userId is null)
            return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        var result = await users.UpdateProfileAsync(
            userId.Value, req.Nickname, req.Avatar, req.Bio, req.Gender);
        return Results.Ok(result.ToResponse());
    }

    private static async Task<IResult> UserProfile(
        long id, ICurrentUserAccessor current, IProfileService profiles)
    {
        var currentUserId = current.UserId ?? 0;
        var option = await profiles.GetProfileAsync(id, currentUserId);
        return option.Match(
            some: dto => Results.Ok(ApiResponse.Ok(dto)),
            none: () => Results.Ok(ApiResponse.Fail(AppErrors.NotFound("用户不存在"))));
    }
}
