namespace Shiguang.Core.Configuration;

/// <summary>应用配置根，对应原 shiguang.yaml。</summary>
public sealed record AppSettings
{
    public int Port { get; init; } = 8082;
    public string[] AllowedOrigins { get; init; } = ["*"];
    public string JwtSecret { get; init; } = "shiguang-dotnet-dev-secret-please-change-in-prod-0123456789";
    public string UploadDir { get; init; } = "./data/uploads";
    public LoggerSettings Logger { get; init; } = new();
    public DatabaseSettings Db { get; init; } = new();
    public RedisSettings Redis { get; init; } = new();
    public ElasticSettings Elastic { get; init; } = new();
}

public sealed record LoggerSettings
{
    public string Filename { get; init; } = "./data/logs/shiguang.log";
    public int MaxSize { get; init; } = 100;
    public int MaxAge { get; init; } = 10;
    public int MaxBackups { get; init; } = 10;
}

public sealed record DatabaseSettings
{
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 5432;
    public string User { get; init; } = "postgres";
    public string Password { get; init; } = "postgres";
    public string Name { get; init; } = "shiguang";
    public int MaxIdleConns { get; init; } = 10;
    public int MaxOpenConns { get; init; } = 100;
    public string LogLevel { get; init; } = "warn";

    public string ToConnectionString() =>
        $"Host={Host};Port={Port};Database={Name};Username={User};Password={Password};" +
        "Pooling=true;Maximum Pool Size=100;Minimum Pool Size=10;Timeout=15;ApplicationName=Shiguang";
}

public sealed record RedisSettings
{
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 6379;
    public string? Password { get; init; }
    public int Database { get; init; } = 0;

    public string ToConnectionString() =>
        $"{Host}:{Port},password={(string.IsNullOrEmpty(Password) ? "" : Password)},defaultDatabase={Database},abortConnect=false";
}

public sealed record ElasticSettings
{
    public string Uri { get; init; } = "http://127.0.0.1:9200";
    public string NoteIndex { get; init; } = "shiguang-notes";
}
