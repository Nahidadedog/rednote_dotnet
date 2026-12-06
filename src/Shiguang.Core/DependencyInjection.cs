using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Shiguang.Core.Caching;
using Shiguang.Core.Common;
using Shiguang.Core.Configuration;
using Shiguang.Core.Data;
using Shiguang.Core.Repositories;
using Shiguang.Core.Search;
using Shiguang.Core.Security;
using Shiguang.Core.Services;

namespace Shiguang.Core;

/// <summary>Core 层依赖装配（函数式风格：纯组合根，集中注册，业务类本身保持无状态单例）。</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddShiguangCore(this IServiceCollection services)
    {
        // 基础设施（单例）
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IDbConnectionFactory>(sp =>
            new NpgsqlConnectionFactory(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AppSettings>>().Value.Db));
        services.AddSingleton<ICacheService, RedisCacheService>();
        services.AddSingleton<INoteSearchService, ElasticNoteSearchService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<SchemaMigrator>();

        // 仓储（无状态，单例）
        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<INoteRepository, NoteRepository>();
        services.AddSingleton<ICommentRepository, CommentRepository>();
        services.AddSingleton<ILikeRepository, LikeRepository>();
        services.AddSingleton<IFavoriteRepository, FavoriteRepository>();
        services.AddSingleton<IFollowRepository, FollowRepository>();

        // 领域服务（无状态，单例；协作者均为单例）
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<IFollowService, FollowService>();
        services.AddSingleton<ILikeService, LikeService>();
        services.AddSingleton<IFavoriteService, FavoriteService>();
        services.AddSingleton<INoteService, NoteService>();
        services.AddSingleton<ICommentService, CommentService>();
        services.AddSingleton<IUploadService, UploadService>();
        services.AddSingleton<IProfileService, ProfileService>();

        DapperSnakeCase.Configure();
        return services;
    }
}
