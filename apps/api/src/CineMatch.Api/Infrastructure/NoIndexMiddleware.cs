namespace CineMatch.Api.Infrastructure;

/// <summary>
/// API answers are data for the app, not pages: they carry "noindex" so a search engine that fetches them (it must, to
/// render the app) never lists them. Set when the response starts, so error responses written by the exception handler have it too.
/// </summary>
public sealed class NoIndexMiddleware(RequestDelegate next)
{
    public const string HeaderValue = "noindex, nofollow";

    public Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/api") || path.StartsWithSegments("/health"))
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["X-Robots-Tag"] = HeaderValue;
                return Task.CompletedTask;
            });
        }
        return next(context);
    }
}
