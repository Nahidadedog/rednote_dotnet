namespace Shiguang.Core.Domain;

/// <summary>逻辑状态：与 Go models.StatusXxx 对齐。</summary>
public static class EntityStatus
{
    public const int Ok = 0;
    public const int Deleted = 1;
}

/// <summary>
/// 持久化实体。Dapper 要求无参构造与可写字段，故实体层保持可写；
/// 对外服务层一律映射为不可变 record（见 Dtos），避免可变数据外泄。
/// </summary>
public sealed class UserEntity
{
    public long Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Avatar { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public long Gender { get; set; }
    public string Password { get; set; } = string.Empty;
    public long Status { get; set; }
    public long CreateTime { get; set; }
    public long UpdateTime { get; set; }
}

public sealed class NoteEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Images { get; set; } = "[]"; // jsonb 文本：URL 数组
    public string Tags { get; set; } = "[]";   // jsonb 文本：标签数组
    public long LikeCount { get; set; }
    public long FavoriteCount { get; set; }
    public long CommentCount { get; set; }
    public long Status { get; set; }
    public long CreateTime { get; set; }
    public long UpdateTime { get; set; }
}

public sealed class CommentEntity
{
    public long Id { get; set; }
    public long NoteId { get; set; }
    public long UserId { get; set; }
    public long ParentId { get; set; }
    public long ReplyToUserId { get; set; }
    public string Content { get; set; } = string.Empty;
    public long Status { get; set; }
    public long CreateTime { get; set; }
}

public sealed class UserLikeEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long NoteId { get; set; }
    public long CreateTime { get; set; }
}

public sealed class FavoriteEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long NoteId { get; set; }
    public long CreateTime { get; set; }
}

public sealed class UserFollowEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long FollowUserId { get; set; }
    public long CreateTime { get; set; }
}
