using Shiguang.Core.Domain;
using Shiguang.Core.Functional;

namespace Shiguang.Core.Services;

public interface IProfileService
{
    Task<Option<UserProfileDto>> GetProfileAsync(long userId, long currentUserId);
}

public sealed class ProfileService(
    IUserService userService,
    IFollowService followService) : IProfileService
{
    public async Task<Option<UserProfileDto>> GetProfileAsync(long userId, long currentUserId)
    {
        var user = await userService.GetAsync(userId);
        if (user is null) return Option<UserProfileDto>.None();

        Task<long> tNote = followService.NoteCountAsync(userId);
        Task<long> tFollowing = followService.FollowingCountAsync(userId);
        Task<long> tFans = followService.FansCountAsync(userId);
        Task<long> tLiked = followService.LikedCountAsync(userId);
        Task<bool> tIsFollowing = followService.IsFollowingAsync(currentUserId, userId);
        await Task.WhenAll((Task)tNote, tFollowing, tFans, tLiked, tIsFollowing);

        return Option<UserProfileDto>.Some(new UserProfileDto(
            UserDto.From(user),
            tNote.Result, tFollowing.Result, tFans.Result, tLiked.Result, tIsFollowing.Result));
    }
}
