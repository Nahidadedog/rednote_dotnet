namespace Shiguang.Core.Domain;

/// <summary>对外 DTO 全部为不可变 record，序列化走 camelCase 与前端契约一致。</summary>
public sealed record AuthorDto(long Id, string Nickname, string Avatar)
{
    public static readonly AuthorDto Empty = new(0, string.Empty, string.Empty);
}

/// <summary>用户公开视图（不含密码）。</summary>
public sealed record UserDto(
    long Id,
    string Username,
    string Nickname,
    string Avatar,
    string Bio,
    int Gender,
    int Status,
    long CreateTime,
    long UpdateTime)
{
    public static UserDto From(UserEntity u) => new(
        u.Id, u.Username, u.Nickname, u.Avatar, u.Bio, (int)u.Gender, (int)u.Status, u.CreateTime, u.UpdateTime);
}

public sealed record NoteDto(
    long Id,
    long UserId,
    string Title,
    string Content,
    IReadOnlyList<string> Images,
    IReadOnlyList<string> Tags,
    long LikeCount,
    long FavoriteCount,
    long CommentCount,
    int Status,
    long CreateTime,
    long UpdateTime,
    AuthorDto? Author,
    bool Liked,
    bool Favorited,
    bool AuthorFollowing);

public sealed record CommentDto(
    long Id,
    long NoteId,
    long UserId,
    long ParentId,
    long ReplyToUserId,
    string Content,
    int Status,
    long CreateTime,
    AuthorDto? User,
    AuthorDto? ReplyTo,
    IReadOnlyList<CommentDto> Children);

public sealed record UserProfileDto(
    UserDto User,
    long NoteCount,
    long FollowingCount,
    long FansCount,
    long LikedCount,
    bool Following);

public sealed record AuthResult(string Token, UserDto User);

// ---------- 请求体（入参也用不可变 record，ASP.NET Core 按 JSON 绑定） ----------

public sealed record RegisterReq(string Username, string Nickname, string Password);
public sealed record LoginReq(string Username, string Password);
public sealed record UpdateProfileReq(string Nickname, string Avatar, string Bio, int Gender);
public sealed record NoteCreateReq(string Title, string Content, IReadOnlyList<string> Images, IReadOnlyList<string> Tags);
public sealed record CommentCreateReq(long NoteId, long ParentId, long ReplyToUserId, string Content);
public sealed record EntityActionReq(long NoteId);
public sealed record FollowReq(long UserId);
