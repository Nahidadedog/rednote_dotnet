using Shiguang.Core.Caching;
using Shiguang.Core.Common;
using Shiguang.Core.Data;
using Shiguang.Core.Domain;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;
using Shiguang.Core.Repositories;
using Shiguang.Core.Search;

namespace Shiguang.Core.Services;

public interface INoteService
{
    Task<Result<NoteDto>> PublishAsync(long userId, string title, string content,
        IReadOnlyList<string> images, IReadOnlyList<string> tags);
    Task<Result<Unit>> DeleteAsync(long userId, long noteId);
    Task<NoteEntity?> GetAsync(long id);
    Task<PageResult<NoteDto>> FeedAsync(long currentUserId, int page, int limit);
    Task<Result<PageResult<NoteDto>>> FollowFeedAsync(long userId, int page, int limit);
    Task<PageResult<NoteDto>> UserNotesAsync(long userId, long currentUserId, int page, int limit);
    Task<PageResult<NoteDto>> UserLikedNotesAsync(long userId, long currentUserId, int page, int limit);
    Task<PageResult<NoteDto>> UserFavoriteNotesAsync(long userId, long currentUserId, int page, int limit);
    Task<PageResult<NoteDto>> SearchAsync(long currentUserId, string keyword, int page, int limit);
    Task<NoteDto?> BuildResponseAsync(NoteEntity note, long currentUserId);
    Task<IReadOnlyList<NoteDto>> BuildResponsesAsync(IReadOnlyList<NoteEntity> notes, long currentUserId);
}

public sealed class NoteService(
    INoteRepository notes,
    ILikeRepository likes,
    IFavoriteRepository favorites,
    IUserService userService,
    ILikeService likeService,
    IFavoriteService favoriteService,
    IFollowService followService,
    INoteSearchService search,
    ICacheService cache,
    IClock clock) : INoteService
{
    private const int TitleMaxRunes = 64;

    // Feed 预热只回填最近一段笔记，超出范围的页码直接回库，二者按 id 倒序天然衔接
    private const int FeedWarmupSize = 1000;

    public async Task<Result<NoteDto>> PublishAsync(
        long userId, string title, string content,
        IReadOnlyList<string> images, IReadOnlyList<string> tags)
    {
        var trimmedTitle = Text.Trim(title);
        var trimmedContent = Text.Trim(content);

        if (images.Count == 0) return AppErrors.Params("请至少上传一张图片");
        if (trimmedTitle.Length == 0) return AppErrors.Params("标题不能为空");
        if (Text.RuneCount(trimmedTitle) > TitleMaxRunes) return AppErrors.Params("标题最多 64 字");

        var now = clock.EpochMillis();
        var entity = new NoteEntity
        {
            UserId = userId,
            Title = trimmedTitle,
            Content = trimmedContent,
            Images = Json.Stringify(images),
            Tags = Json.Stringify(tags ?? Array.Empty<string>()),
            CreateTime = now,
            UpdateTime = now,
        };
        entity.Id = await notes.CreateAsync(entity);

        // 写后同步：ES 索引 + 全局 Feed 缓存（best-effort）
        await search.IndexAsync(new NoteSearchDocument
        {
            Id = entity.Id,
            UserId = entity.UserId,
            Title = entity.Title,
            Content = entity.Content,
            Tags = (tags ?? Array.Empty<string>()).ToArray(),
            Status = EntityStatus.Ok,
            CreateTime = entity.CreateTime,
        });
        await cache.ZAddAsync(CacheKeys.GlobalFeed, entity.Id, now);

        return (await BuildResponseAsync(entity, userId))!;
    }

    public async Task<Result<Unit>> DeleteAsync(long userId, long noteId)
    {
        var note = await notes.GetAsync(noteId);
        if (note is null || note.Status == EntityStatus.Deleted)
            return AppErrors.NotFound("笔记不存在");
        if (note.UserId != userId)
            return AppErrors.NoPermission();

        await notes.UpdateColumnsAsync(noteId, new Dictionary<string, object?>
        {
            ["status"] = EntityStatus.Deleted,
            ["update_time"] = clock.EpochMillis(),
        });
        await search.UpdateDeletedAsync(noteId);
        await cache.ZRemoveAsync(CacheKeys.GlobalFeed, noteId);
        return Results.Ok();
    }

    public Task<NoteEntity?> GetAsync(long id) => notes.GetAsync(id);

    public async Task<PageResult<NoteDto>> FeedAsync(long currentUserId, int page, int limit)
    {
        var offset = (Math.Max(1, page) - 1) * limit;

        // 冷启动预热：Redis 可用但 Feed 为空时，从 DB 回填最新一批笔记
        var cachedTotal = cache.IsAvailable ? await cache.ZCountAsync(CacheKeys.GlobalFeed) : 0;
        if (cache.IsAvailable && cachedTotal == 0)
        {
            await WarmupFeedAsync();
            cachedTotal = await cache.ZCountAsync(CacheKeys.GlobalFeed);
        }

        if (cachedTotal > offset)
        {
            var cachedIds = await cache.ZGetLatestAsync(CacheKeys.GlobalFeed, offset, limit);
            var entities = await notes.FindByIdsAsync(cachedIds);
            var byId = entities.ToDictionary(n => n.Id);
            // 严格按缓存中的时间顺序返回；已删除的 id 被 FindByIdsAsync 过滤后直接跳过
            var list = cachedIds.Where(byId.ContainsKey).Select(id => byId[id]).ToArray();

            // 总数以 DB 为准：缓存只持有最近一段，用缓存总数会让老笔记在分页里"消失"
            var total = await notes.CountAsync(Cnd.Create().Eq("status", EntityStatus.Ok));
            var dtos = await BuildResponsesAsync(list, currentUserId);
            return new PageResult<NoteDto>(dtos, Paging.Of(page, limit, total));
        }

        // 缓存覆盖不到本页（Redis 不可用或页码超出预热范围），回库
        var cnd = Cnd.Create().Eq("status", EntityStatus.Ok).Desc("id").Page(page, limit);
        var (items, paging) = await notes.PageAsync(cnd);
        return new PageResult<NoteDto>(await BuildResponsesAsync(items, currentUserId), paging);
    }

    private async Task WarmupFeedAsync()
    {
        var cnd = Cnd.Create().Eq("status", EntityStatus.Ok).Desc("id").Page(1, FeedWarmupSize);
        var (items, _) = await notes.PageAsync(cnd);
        // ZAdd 幂等（同 member 覆盖 score），并发预热无害
        foreach (var n in items)
            await cache.ZAddAsync(CacheKeys.GlobalFeed, n.Id, n.CreateTime);
    }

    public async Task<Result<PageResult<NoteDto>>> FollowFeedAsync(long userId, int page, int limit)
    {
        var followIds = await followService.GetFollowingIdsAsync(userId);
        if (followIds.Count == 0)
            return PageResult<NoteDto>.Empty(Paging.Of(page, limit, 0));

        var cnd = Cnd.Create()
            .Eq("status", EntityStatus.Ok)
            .In("user_id", followIds)
            .Desc("id")
            .Page(page, limit);
        var (items, paging) = await notes.PageAsync(cnd);
        return new PageResult<NoteDto>(await BuildResponsesAsync(items, userId), paging);
    }

    public async Task<PageResult<NoteDto>> UserNotesAsync(long userId, long currentUserId, int page, int limit)
    {
        var cnd = Cnd.Create()
            .Eq("status", EntityStatus.Ok).Eq("user_id", userId)
            .Desc("id").Page(page, limit);
        var (items, paging) = await notes.PageAsync(cnd);
        return new PageResult<NoteDto>(await BuildResponsesAsync(items, currentUserId), paging);
    }

    public async Task<PageResult<NoteDto>> UserLikedNotesAsync(long userId, long currentUserId, int page, int limit)
    {
        var (likedRows, paging) = await likes.PageAsync(
            Cnd.Create().Eq("user_id", userId).Desc("id").Page(page, limit));
        var noteIds = likedRows.Select(l => l.NoteId).ToArray();
        var entities = await notes.FindByIdsAsync(noteIds);
        // FindByIdsAsync 按 id 排序，需要按点赞时间（行 id 倒序）重排
        var byId = entities.ToDictionary(n => n.Id);
        var ordered = noteIds.Where(byId.ContainsKey).Select(id => byId[id]).ToArray();
        return new PageResult<NoteDto>(await BuildResponsesAsync(ordered, currentUserId), paging);
    }

    public async Task<PageResult<NoteDto>> UserFavoriteNotesAsync(long userId, long currentUserId, int page, int limit)
    {
        var (favRows, paging) = await favorites.PageAsync(
            Cnd.Create().Eq("user_id", userId).Desc("id").Page(page, limit));
        var noteIds = favRows.Select(f => f.NoteId).ToArray();
        var entities = await notes.FindByIdsAsync(noteIds);
        var byId = entities.ToDictionary(n => n.Id);
        var ordered = noteIds.Where(byId.ContainsKey).Select(id => byId[id]).ToArray();
        return new PageResult<NoteDto>(await BuildResponsesAsync(ordered, currentUserId), paging);
    }

    public async Task<PageResult<NoteDto>> SearchAsync(
        long currentUserId, string keyword, int page, int limit)
    {
        var kw = Text.Trim(keyword);

        // 关键字非空：先走 ES 全文检索；ES 不可用或零命中时都回退 PostgreSQL ILIKE
        // （standard 分词对中文只有单字粒度，数据库模糊匹配能补上漏网的）
        if (kw.Length > 0)
        {
            var result = await search.SearchIdsAsync(kw, page, limit);
            if (result.Available && result.Ids.Count > 0)
            {
                var entities = await notes.FindByIdsAsync(result.Ids);
                var byId = entities.ToDictionary(n => n.Id);
                // 按 ES 返回的时间倒序顺序回表组装
                var ordered = result.Ids.Where(byId.ContainsKey).Select(id => byId[id]).ToArray();
                return new PageResult<NoteDto>(
                    await BuildResponsesAsync(ordered, currentUserId),
                    Paging.Of(page, limit, result.Total));
            }
        }

        var cnd = Cnd.Create().Eq("status", EntityStatus.Ok).Desc("id").Page(page, limit);
        if (kw.Length > 0)
        {
            // 参数化 ILIKE 兜底（等价原 Go 实现）
            cnd = cnd.RawWhere("(title ILIKE @p0 OR content ILIKE @p0 OR tags::text ILIKE @p0)",
                $"%{kw}%");
        }
        var (items, paging) = await notes.PageAsync(cnd);
        return new PageResult<NoteDto>(await BuildResponsesAsync(items, currentUserId), paging);
    }

    public async Task<IReadOnlyList<NoteDto>> BuildResponsesAsync(
        IReadOnlyList<NoteEntity> noteList, long currentUserId)
    {
        if (noteList.Count == 0) return Array.Empty<NoteDto>();

        var noteIds = NoteAssembler.NoteIdsOf(noteList);
        var authorIds = NoteAssembler.AuthorIdsOf(noteList);
        var users = await userService.GetByIdsAsync(authorIds);
        var liked = await likeService.GetLikedNoteIdsAsync(currentUserId, noteIds);
        var favorited = await favoriteService.GetFavoritedNoteIdsAsync(currentUserId, noteIds);
        var followedAuthors = await followService.GetFollowedIdsAsync(currentUserId, authorIds);

        return NoteAssembler.ToDtos(noteList, users, liked, favorited, followedAuthors);
    }

    public async Task<NoteDto?> BuildResponseAsync(NoteEntity note, long currentUserId)
    {
        var dtos = await BuildResponsesAsync(new[] { note }, currentUserId);
        return dtos.Count == 0 ? null : dtos[0];
    }
}
