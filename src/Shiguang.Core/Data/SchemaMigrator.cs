using Dapper;
using Microsoft.Extensions.Logging;

namespace Shiguang.Core.Data;

/// <summary>
/// 启动时幂等建表（对应 GORM AutoMigrate）。纯 DDL，IF NOT EXISTS 保证可重复执行。
/// </summary>
public sealed class SchemaMigrator(
    IDbConnectionFactory connectionFactory,
    ILogger<SchemaMigrator> logger)
{
    private const string Sql = """
        CREATE TABLE IF NOT EXISTS users (
            id           BIGSERIAL PRIMARY KEY,
            username     VARCHAR(32)  NOT NULL UNIQUE,
            nickname     VARCHAR(32)  NOT NULL DEFAULT '',
            avatar       VARCHAR(256) NOT NULL DEFAULT '',
            bio          VARCHAR(512) NOT NULL DEFAULT '',
            gender       INTEGER      NOT NULL DEFAULT 0,
            password     VARCHAR(128) NOT NULL DEFAULT '',
            status       INTEGER      NOT NULL DEFAULT 0,
            create_time  BIGINT       NOT NULL DEFAULT 0,
            update_time  BIGINT       NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS notes (
            id             BIGSERIAL PRIMARY KEY,
            user_id        BIGINT       NOT NULL,
            title          VARCHAR(128) NOT NULL DEFAULT '',
            content        TEXT         NOT NULL DEFAULT '',
            images         JSONB        NOT NULL DEFAULT '[]'::jsonb,
            tags           JSONB        NOT NULL DEFAULT '[]'::jsonb,
            like_count     BIGINT       NOT NULL DEFAULT 0,
            favorite_count BIGINT       NOT NULL DEFAULT 0,
            comment_count  BIGINT       NOT NULL DEFAULT 0,
            status         INTEGER      NOT NULL DEFAULT 0,
            create_time    BIGINT       NOT NULL DEFAULT 0,
            update_time    BIGINT       NOT NULL DEFAULT 0
        );
        CREATE INDEX IF NOT EXISTS idx_notes_user_id     ON notes (user_id);
        CREATE INDEX IF NOT EXISTS idx_notes_status      ON notes (status);
        CREATE INDEX IF NOT EXISTS idx_notes_create_time ON notes (create_time);

        CREATE TABLE IF NOT EXISTS comments (
            id               BIGSERIAL PRIMARY KEY,
            note_id          BIGINT NOT NULL,
            user_id          BIGINT NOT NULL,
            parent_id        BIGINT NOT NULL DEFAULT 0,
            reply_to_user_id BIGINT NOT NULL DEFAULT 0,
            content          TEXT   NOT NULL DEFAULT '',
            status           INTEGER NOT NULL DEFAULT 0,
            create_time      BIGINT NOT NULL DEFAULT 0
        );
        CREATE INDEX IF NOT EXISTS idx_comments_note_id   ON comments (note_id);
        CREATE INDEX IF NOT EXISTS idx_comments_user_id   ON comments (user_id);
        CREATE INDEX IF NOT EXISTS idx_comments_parent_id ON comments (parent_id);

        CREATE TABLE IF NOT EXISTS user_likes (
            id          BIGSERIAL PRIMARY KEY,
            user_id     BIGINT NOT NULL,
            note_id     BIGINT NOT NULL,
            create_time BIGINT NOT NULL DEFAULT 0,
            UNIQUE (user_id, note_id)
        );
        CREATE INDEX IF NOT EXISTS idx_user_likes_note_id ON user_likes (note_id);

        CREATE TABLE IF NOT EXISTS favorites (
            id          BIGSERIAL PRIMARY KEY,
            user_id     BIGINT NOT NULL,
            note_id     BIGINT NOT NULL,
            create_time BIGINT NOT NULL DEFAULT 0,
            UNIQUE (user_id, note_id)
        );
        CREATE INDEX IF NOT EXISTS idx_favorites_note_id ON favorites (note_id);

        CREATE TABLE IF NOT EXISTS user_follows (
            id             BIGSERIAL PRIMARY KEY,
            user_id        BIGINT NOT NULL,
            follow_user_id BIGINT NOT NULL,
            create_time    BIGINT NOT NULL DEFAULT 0,
            UNIQUE (user_id, follow_user_id)
        );
        CREATE INDEX IF NOT EXISTS idx_user_follows_follow_user_id ON user_follows (follow_user_id);
        """;

    public async Task MigrateAsync()
    {
        using var conn = connectionFactory.Open();
        await conn.ExecuteAsync(Sql);
        logger.LogInformation("数据库连接成功，结构迁移完成（幂等建表）");
    }
}
