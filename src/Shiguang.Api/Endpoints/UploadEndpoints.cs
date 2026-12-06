using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shiguang.Api.Auth;
using Shiguang.Api.Contracts;
using Shiguang.Core.Errors;
using Shiguang.Core.Services;

namespace Shiguang.Api.Endpoints;

public static class UploadEndpoints
{
    public static void MapUpload(this IEndpointRouteBuilder app)
    {
        app.MapPost("/upload", Upload);
    }

    private static async Task<IResult> Upload(HttpContext ctx, ICurrentUserAccessor current, IUploadService uploads)
    {
        if (current.UserId is null)
            return Results.Ok(ApiResponse.Fail(AppErrors.NotLogin()));

        var form = await ctx.Request.ReadFormAsync();
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return Results.Ok(ApiResponse.Fail(AppErrors.Params("请选择文件")));

        await using var stream = file.OpenReadStream();
        var result = await uploads.SaveImageAsync(stream, file.FileName, file.Length);
        return Results.Ok(result.IsSuccess
            ? ApiResponse.Ok(new { url = result.Value })
            : ApiResponse.Fail(result.Error!));
    }
}
