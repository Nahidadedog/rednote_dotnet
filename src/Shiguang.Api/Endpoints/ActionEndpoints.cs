using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shiguang.Api.Auth;
using Shiguang.Api.Contracts;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Services;

namespace Shiguang.Api.Endpoints;

/// <summary>点赞 / 收藏 / 关注 端点。</summary>
public static class ActionEndpoints
{
    public static void MapActions(this IEndpointRouteBuilder app)
    {
        app.MapPost("/like/add", (EntityActionReq r, ICurrentUserAccessor c, ILikeService s) =>
            RunAsync(c, uid => s.LikeAsync(uid, r.NoteId)));
        app.MapPost("/like/remove", (EntityActionReq r, ICurrentUserAccessor c, ILikeService s) =>
            RunAsync(c, uid => s.UnlikeAsync(uid, r.NoteId)));

        app.MapPost("/favorite/add", (EntityActionReq r, ICurrentUserAccessor c, IFavoriteService s) =>
            RunAsync(c, uid => s.FavoriteAsync(uid, r.NoteId)));
        app.MapPost("/favorite/remove", (EntityActionReq r, ICurrentUserAccessor c, IFavoriteService s) =>
            RunAsync(c, uid => s.UnfavoriteAsync(uid, r.NoteId)));

        app.MapPost("/follow/add", (FollowReq r, ICurrentUserAccessor c, IFollowService s) =>
            RunAsync(c, uid => s.FollowAsync(uid, r.UserId)));
        app.MapPost("/follow/remove", (FollowReq r, ICurrentUserAccessor c, IFollowService s) =>
            RunAsync(c, uid => s.UnfollowAsync(uid, r.UserId)));
    }

    private static async Task<IResult> RunAsync(
        ICurrentUserAccessor current, Func<long, Task<Core.Functional.Result<Core.Functional.Unit>>> action)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));
        return Results.Ok((await action(userId.Value)).ToResponse());
    }
}
