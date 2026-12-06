using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shiguang.Api.Auth;
using Shiguang.Api.Contracts;
using Shiguang.Core.Errors;
using Shiguang.Core.Services;

namespace Shiguang.Api.Endpoints;

public static class CommentEndpoints
{
    public static void MapComments(this IEndpointRouteBuilder app)
    {
        var comments = app.MapGroup("/comment");
        comments.MapPost("/create", Create);
        comments.MapGet("/list", List);
        comments.MapPost("/delete/{id:long}", Delete);
    }

    private static async Task<IResult> Create(
        Core.Domain.CommentCreateReq req,
        ICurrentUserAccessor current,
        ICommentService commentService)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        var result = await commentService.CreateAsync(
            userId.Value, req.NoteId, req.ParentId, req.ReplyToUserId, req.Content);
        return Results.Ok(result.ToResponse());
    }

    private static async Task<IResult> List(HttpContext ctx, ICommentService commentService)
    {
        var page = int.TryParse(ctx.Request.Query["page"], out var p) ? p : 1;
        var limit = int.TryParse(ctx.Request.Query["limit"], out var l) ? l : 10;
        var noteId = long.TryParse(ctx.Request.Query["noteId"], out var n) ? n : 0;

        var result = await commentService.ListByNoteAsync(noteId, page, limit is <= 0 or > 100 ? 10 : limit);
        return Results.Ok(result.ToPageResponse());
    }

    private static async Task<IResult> Delete(
        long id, ICurrentUserAccessor current, ICommentService commentService)
    {
        var userId = current.UserId;
        if (userId is null) return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        return Results.Ok((await commentService.DeleteAsync(userId.Value, id)).ToResponse());
    }
}
