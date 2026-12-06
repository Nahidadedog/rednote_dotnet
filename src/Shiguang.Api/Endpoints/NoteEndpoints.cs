using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shiguang.Api.Auth;
using Shiguang.Api.Contracts;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Services;

namespace Shiguang.Api.Endpoints;

public static class NoteEndpoints
{
    /// <summary>分页参数解析（对应 Go getPageParams，钳制 limit 在 1..100，默认 20）。</summary>
    private static (int Page, int Limit) PageOf(HttpContext ctx)
    {
        var page = ParseOr(ctx.Request.Query["page"], 1);
        var limitRaw = ParseOr(ctx.Request.Query["limit"], 20);
        var limit = limitRaw is <= 0 or > 100 ? 20 : limitRaw;
        return (page, limit);
    }

    private static int ParseOr(Microsoft.Extensions.Primitives.StringValues value, int fallback) =>
        int.TryParse(value.ToString(), out var n) ? n : fallback;

    public static void MapNotes(this IEndpointRouteBuilder app)
    {
        var notes = app.MapGroup("/note");
        notes.MapPost("/create", Create);
        notes.MapGet("/feed", Feed);
        notes.MapGet("/follow_feed", FollowFeed);
        notes.MapGet("/user_notes", UserNotes);
        notes.MapGet("/user_likes", UserLikes);
        notes.MapGet("/user_favorites", UserFavorites);
        notes.MapGet("/search", Search);
        notes.MapPost("/delete/{id:long}", Delete);
        notes.MapGet("/{id:long}", Detail);
    }

    private static async Task<IResult> Create(
        NoteCreateReq req, ICurrentUserAccessor current, INoteService noteService)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        var result = await noteService.PublishAsync(
            userId.Value, req.Title, req.Content,
            req.Images ?? Array.Empty<string>(),
            req.Tags ?? Array.Empty<string>());
        return Results.Ok(result.ToResponse());
    }

    private static async Task<IResult> Detail(long id, ICurrentUserAccessor current, INoteService noteService)
    {
        var note = await noteService.GetAsync(id);
        if (note is null || note.Status == EntityStatus.Deleted)
            return Results.Ok(ApiResponse.Fail(AppErrors.NotFound("笔记不存在")));

        var dto = await noteService.BuildResponseAsync(note, current.UserId ?? 0);
        return Results.Ok(ApiResponse.Ok(dto));
    }

    private static async Task<IResult> Feed(HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var (page, limit) = PageOf(ctx);
        var result = await noteService.FeedAsync(current.UserId ?? 0, page, limit);
        return Results.Ok(result.ToPageResponse());
    }

    private static async Task<IResult> FollowFeed(
        HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        var (page, limit) = PageOf(ctx);
        var result = await noteService.FollowFeedAsync(userId.Value, page, limit);
        return Results.Ok(result.IsSuccess
            ? result.Value!.ToPageResponse()
            : ApiResponse.Fail(result.Error!));
    }

    private static async Task<IResult> UserNotes(
        HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var (page, limit) = PageOf(ctx);
        var targetUserId = ParseOr(ctx.Request.Query["userId"], 0);
        return Results.Ok((await noteService.UserNotesAsync(
            targetUserId, current.UserId ?? 0, page, limit)).ToPageResponse());
    }

    private static async Task<IResult> UserLikes(
        HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var (page, limit) = PageOf(ctx);
        var targetUserId = ParseOr(ctx.Request.Query["userId"], 0);
        return Results.Ok((await noteService.UserLikedNotesAsync(
            targetUserId, current.UserId ?? 0, page, limit)).ToPageResponse());
    }

    private static async Task<IResult> UserFavorites(
        HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var (page, limit) = PageOf(ctx);
        var targetUserId = ParseOr(ctx.Request.Query["userId"], 0);
        return Results.Ok((await noteService.UserFavoriteNotesAsync(
            targetUserId, current.UserId ?? 0, page, limit)).ToPageResponse());
    }

    private static async Task<IResult> Search(HttpContext ctx, ICurrentUserAccessor current, INoteService noteService)
    {
        var (page, limit) = PageOf(ctx);
        var q = ctx.Request.Query["q"].ToString();
        var result = await noteService.SearchAsync(current.UserId ?? 0, q, page, limit);
        return Results.Ok(result.ToPageResponse());
    }

    private static async Task<IResult> Delete(
        long id, ICurrentUserAccessor current, INoteService noteService)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        return Results.Ok((await noteService.DeleteAsync(userId.Value, id)).ToResponse());
    }
}
