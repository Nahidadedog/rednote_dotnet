using Shiguang.Core.Common;
using Shiguang.Core.Domain;

namespace Shiguang.Core.Services;

/// <summary>
/// 笔记响应组装器：纯静态函数。把实体 + 作者表 + 交互状态集合组合成对外 DTO，无副作用。
/// </summary>
public static class NoteAssembler
{
    public static NoteDto ToDto(
        NoteEntity note,
        IReadOnlyDictionary<long, UserEntity> users,
        IReadOnlySet<long> likedIds,
        IReadOnlySet<long> favoritedIds,
        IReadOnlySet<long> followedAuthorIds)
    {
        AuthorDto? author =
            users.TryGetValue(note.UserId, out var u)
                ? new AuthorDto(u.Id, u.Nickname, u.Avatar)
                : null;

        return new NoteDto(
            note.Id,
            note.UserId,
            note.Title,
            note.Content,
            Json.ParseStringArray(note.Images),
            Json.ParseStringArray(note.Tags),
            note.LikeCount,
            note.FavoriteCount,
            note.CommentCount,
            (int)note.Status,
            note.CreateTime,
            note.UpdateTime,
            author,
            likedIds.Contains(note.Id),
            favoritedIds.Contains(note.Id),
            followedAuthorIds.Contains(note.UserId));
    }

    public static IReadOnlyList<NoteDto> ToDtos(
        IReadOnlyList<NoteEntity> notes,
        IReadOnlyDictionary<long, UserEntity> users,
        IReadOnlySet<long> likedIds,
        IReadOnlySet<long> favoritedIds,
        IReadOnlySet<long> followedAuthorIds) =>
        notes.Select(n => ToDto(n, users, likedIds, favoritedIds, followedAuthorIds)).ToArray();

    /// <summary>收集一批笔记涉及的去重作者 id（纯函数）。</summary>
    public static IReadOnlyList<long> AuthorIdsOf(IReadOnlyCollection<NoteEntity> notes) =>
        notes.Select(n => n.UserId).Distinct().ToArray();

    /// <summary>收集一批笔记的 id（纯函数）。</summary>
    public static IReadOnlyList<long> NoteIdsOf(IReadOnlyCollection<NoteEntity> notes) =>
        notes.Select(n => n.Id).ToArray();
}
