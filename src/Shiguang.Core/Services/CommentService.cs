using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;

namespace Shiguang.Core.Services;

public interface ICommentService
{
    Task<Result<CommentEntity>> CreateAsync(long userId, long noteId, long parentId, long replyToUserId, string content);
    Task<Result<Unit>> DeleteAsync(long userId, long commentId);
    Task<PageResult<CommentDto>> ListByNoteAsync(long noteId, int page, int limit);
}

public sealed class CommentService(
    ICommentRepository comments,
    INoteRepository notes,
    IUserService userService,
    IClock clock,
    IDbConnectionFactory connectionFactory) : ICommentService
{
    private const int ContentMaxRunes = 500;

    public async Task<Result<CommentEntity>> CreateAsync(
        long userId, long noteId, long parentId, long replyToUserId, string content)
    {
        var text = Text.Trim(content);
        if (text.Length == 0) return AppErrors.Params("评论内容不能为空");
        if (Text.RuneCount(text) > ContentMaxRunes) return AppErrors.Params("评论最多 500 字");

        var note = await notes.GetAsync(noteId);
        if (note is null || note.Status == EntityStatus.Deleted)
            return AppErrors.NotFound("笔记不存在");

        var effectiveParent = parentId;
        if (parentId > 0)
        {
            var parent = await comments.GetAsync(parentId);
            if (parent is null || parent.NoteId != noteId || parent.Status == EntityStatus.Deleted)
                return AppErrors.NotFound("父评论不存在");
            // 统一挂到一级评论下，最多两级
            if (parent.ParentId > 0) effectiveParent = parent.ParentId;
        }

        var comment = new CommentEntity
        {
            NoteId = noteId,
            UserId = userId,
            ParentId = effectiveParent,
            ReplyToUserId = replyToUserId,
            Content = text,
            CreateTime = clock.EpochMillis(),
        };

        // 原子化：插入评论 + 评论计数 +1 在同一个事务中
        await using var uow = new NpgsqlUnitOfWork(connectionFactory);
        try
        {
            comment.Id = await comments.CreateAsync(comment, uow);
            await notes.IncrColumnAsync(noteId, "comment_count", 1, uow);
            uow.Commit();
        }
        catch
        {
            uow.Rollback();
            throw;
        }

        return comment;
    }

    public async Task<Result<Unit>> DeleteAsync(long userId, long commentId)
    {
        var comment = await comments.GetAsync(commentId);
        if (comment is null || comment.Status == EntityStatus.Deleted)
            return AppErrors.NotFound("评论不存在");
        if (comment.UserId != userId)
            return AppErrors.NoPermission();

        // 原子化：标记删除评论 + 评论计数 -1 在同一个事务中
        await using var uow = new NpgsqlUnitOfWork(connectionFactory);
        try
        {
            await comments.UpdateColumnsAsync(commentId,
                new Dictionary<string, object?> { ["status"] = EntityStatus.Deleted }, uow);
            await notes.IncrColumnAsync(comment.NoteId, "comment_count", -1, uow);
            uow.Commit();
        }
        catch
        {
            uow.Rollback();
            throw;
        }

        return Results.Ok();
    }

    public async Task<PageResult<CommentDto>> ListByNoteAsync(long noteId, int page, int limit)
    {
        // 一级评论分页
        var (roots, paging) = await comments.PageAsync(
            Cnd.Create()
                .Eq("note_id", noteId)
                .Eq("parent_id", 0)
                .Eq("status", EntityStatus.Ok)
                .Desc("id")
                .Page(page, limit));

        var rootIds = roots.Select(c => c.Id).ToArray();

        // 每个一级评论携带其全部回复
        var children = rootIds.Length == 0
            ? Array.Empty<CommentEntity>()
            : (await comments.FindAsync(
                Cnd.Create()
                    .In("parent_id", rootIds)
                    .Eq("status", EntityStatus.Ok)
                    .Asc("id")));

        // 一次性取齐所有涉及用户，避免 N+1
        var userIds = roots.Select(c => c.UserId)
            .Concat(children.SelectMany(c => new[] { c.UserId, c.ReplyToUserId }))
            .Where(id => id > 0)
            .Distinct()
            .ToArray();
        var users = await userService.GetByIdsAsync(userIds);

        AuthorDto? AuthorOf(long id) =>
            users.TryGetValue(id, out var u) ? new AuthorDto(u.Id, u.Nickname, u.Avatar) : null;

        var childrenByRoot = children
            .GroupBy(c => c.ParentId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(c => new CommentDto(
                    c.Id, c.NoteId, c.UserId, c.ParentId, c.ReplyToUserId, c.Content,
                    (int)c.Status, c.CreateTime, AuthorOf(c.UserId), AuthorOf(c.ReplyToUserId),
                    Array.Empty<CommentDto>())).ToArray() as IReadOnlyList<CommentDto>);

        var result = roots.Select(c => new CommentDto(
            c.Id, c.NoteId, c.UserId, c.ParentId, c.ReplyToUserId, c.Content,
            (int)c.Status, c.CreateTime,
            AuthorOf(c.UserId),
            null,
            childrenByRoot.TryGetValue(c.Id, out var kids) ? kids : Array.Empty<CommentDto>()))
            .ToArray();

        return new PageResult<CommentDto>(result, paging);
    }
}
