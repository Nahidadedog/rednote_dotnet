using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;

namespace Shiguang.Core.Services;

public interface IFavoriteService
{
    Task<Result<Unit>> FavoriteAsync(long userId, long noteId);
    Task<Result<Unit>> UnfavoriteAsync(long userId, long noteId);
    Task<IReadOnlySet<long>> GetFavoritedNoteIdsAsync(long userId, IReadOnlyCollection<long> noteIds);
}

public sealed class FavoriteService(
    IFavoriteRepository favorites,
    INoteRepository noteRepository,
    IClock clock) : IFavoriteService
{
    public async Task<Result<Unit>> FavoriteAsync(long userId, long noteId)
    {
        var note = await noteRepository.GetAsync(noteId);
        if (note is null || note.Status == EntityStatus.Deleted)
            return AppErrors.NotFound("笔记不存在");

        // 原子操作：插入记录 + 计数自增在同一个事务中（仓储层保证）
        await favorites.ToggleFavoriteAsync(userId, noteId, clock.EpochMillis());
        return Results.Ok();
    }

    public async Task<Result<Unit>> UnfavoriteAsync(long userId, long noteId)
    {
        await favorites.ToggleUnfavoriteAsync(userId, noteId);
        return Results.Ok();
    }

    public async Task<IReadOnlySet<long>> GetFavoritedNoteIdsAsync(long userId, IReadOnlyCollection<long> noteIds)
    {
        if (userId <= 0 || noteIds.Count == 0) return new HashSet<long>();

        var list = await favorites.FindAsync(
            Cnd.Create().Eq("user_id", userId).In("note_id", noteIds));
        return list.Select(f => f.NoteId).ToHashSet();
    }
}
