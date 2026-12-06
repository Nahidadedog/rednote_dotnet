using Microsoft.Extensions.Options;
using Shiguang.Core.Common;
using Shiguang.Core.Configuration;
using Shiguang.Core.Errors;
using Shiguang.Core.Functional;

namespace Shiguang.Core.Services;

public interface IUploadService
{
    Task<Result<string>> SaveImageAsync(Stream content, string fileName, long size);
}

public sealed class UploadService(IOptions<AppSettings> settings, IClock clock) : IUploadService
{
    private const long MaxUploadSize = 20 * 1024 * 1024; // 20MB

    private static readonly IReadOnlySet<string> AllowedExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

    public async Task<Result<string>> SaveImageAsync(Stream content, string fileName, long size)
    {
        if (size > MaxUploadSize) return AppErrors.Params("图片不能超过 20MB");

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            return AppErrors.Params("仅支持 jpg/png/gif/webp 图片");

        var now = clock.UtcNow;
        // 目录结构 images/yyyy/MM/dd，与 Go 版一致
        var relDir = Path.Combine("images", now.ToString("yyyy"), now.ToString("MM"), now.ToString("dd"));
        var absDir = Path.Combine(settings.Value.UploadDir, relDir);
        Directory.CreateDirectory(absDir);

        var newFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var absPath = Path.Combine(absDir, newFileName);

        await using (var fs = File.Create(absPath))
        {
            await content.CopyToAsync(fs);
        }

        var url = "/uploads/" + Path.Combine(relDir, newFileName).Replace('\\', '/');
        return url;
    }
}
