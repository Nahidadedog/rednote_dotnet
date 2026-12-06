using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;

namespace Shiguang.Core.Services;

public interface IFollowService
{
    Task<bool> IsFollowingAsync(long userId, long followUserId);
    Task<Result<Unit>> FollowAsync(long userId, long followUserId);
    Task<Result<Unit>> UnfollowAsync(long userId, long followUserId);
    Task<IReadOnlyList<long>> GetFollowingIdsAsync(long userId);

    /// <summary>在一批目标用户中过滤出当前用户已关注的 id 集合（用于列表页批量标记关注状态）。</summary>
    Task<IReadOnlySet<long>> GetFollowedIdsAsync(long userId, IReadOnlyCollection<long> targetUserIds);

    Task<long> FollowingCountAsync(long userId);
    Task<long> FansCountAsync(long userId);
    Task<long> NoteCountAsync(long userId);
    Task<long> LikedCountAsync(long userId);
}

public sealed class FollowService(
    IFollowRepository follows,
    IUserRepository users,
    INoteRepository notes,
    ILikeRepository likes,
    IClock clock) : IFollowService
{
    public async Task<bool> IsFollowingAsync(long userId, long followUserId) =>
        userId > 0 && followUserId > 0 &&
        (await follows.FindOneAsync(userId, followUserId)) is not null;

    public async Task<Result<Unit>> FollowAsync(long userId, long followUserId)
    {
        if (userId == followUserId) return AppErrors.Params("不能关注自己");
        if (await users.GetAsync(followUserId) is null) return AppErrors.NotFound("用户不存在");

        await follows.ToggleFollowAsync(userId, followUserId, clock.EpochMillis());
        return Results.Ok();
    }

    public async Task<Result<Unit>> UnfollowAsync(long userId, long followUserId)
    {
        await follows.ToggleUnfollowAsync(userId, followUserId);
        return Results.Ok();
    }

    public async Task<IReadOnlyList<long>> GetFollowingIdsAsync(long userId)
    {
        var list = await follows.FindAsync(Cnd.Create().Eq("user_id", userId));
        return list.Select(f => f.FollowUserId).ToArray();
    }

    public async Task<IReadOnlySet<long>> GetFollowedIdsAsync(long userId, IReadOnlyCollection<long> targetUserIds)
    {
        if (userId <= 0 || targetUserIds.Count == 0) return new HashSet<long>();

        var list = await follows.FindAsync(
            Cnd.Create().Eq("user_id", userId).In("follow_user_id", targetUserIds));
        return list.Select(f => f.FollowUserId).ToHashSet();
    }

    public Task<long> FollowingCountAsync(long userId) =>
        follows.CountAsync(Cnd.Create().Eq("user_id", userId));

    public Task<long> FansCountAsync(long userId) =>
        follows.CountAsync(Cnd.Create().Eq("follow_user_id", userId));

    public Task<long> NoteCountAsync(long userId) =>
        notes.CountAsync(Cnd.Create().Eq("user_id", userId).Eq("status", EntityStatus.Ok));

    public Task<long> LikedCountAsync(long userId) =>
        likes.CountAsync(Cnd.Create().Eq("user_id", userId));
}
