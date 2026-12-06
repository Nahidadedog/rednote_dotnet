using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;

namespace Shiguang.Core.Services;

public interface ILikeService
{
    Task<Result<Unit>> LikeAsync(long userId, long noteId);
    Task<Result<Unit>> UnlikeAsync(long userId, long noteId);
    Task<IReadOnlySet<long>> GetLikedNoteIdsAsync(long userId, IReadOnlyCollection<long> noteIds);
}

public sealed class LikeService(
    ILikeRepository likes,
    INoteRepository noteRepository,
    IClock clock) : ILikeService
{
    public async Task<Result<Unit>> LikeAsync(long userId, long noteId)
    {
        var note = await noteRepository.GetAsync(noteId);
        if (note is null || note.Status == EntityStatus.Deleted)
            return AppErrors.NotFound("笔记不存在");

        // 原子操作：插入记录 + 计数自增在同一个事务中（仓储层保证）
        await likes.ToggleLikeAsync(userId, noteId, clock.EpochMillis());
        return Results.Ok();
    }

    public async Task<Result<Unit>> UnlikeAsync(long userId, long noteId)
    {
        await likes.ToggleUnlikeAsync(userId, noteId);
        return Results.Ok();
    }

    /// <summary>批量返回当前用户已点赞的笔记 id 集合（供列表页渲染 liked 标记）。</summary>
    public async Task<IReadOnlySet<long>> GetLikedNoteIdsAsync(long userId, IReadOnlyCollection<long> noteIds)
    {
        if (userId <= 0 || noteIds.Count == 0) return new HashSet<long>();

        var list = await likes.FindAsync(
            Cnd.Create().Eq("user_id", userId).In("note_id", noteIds));
        return list.Select(l => l.NoteId).ToHashSet();
    }
}
