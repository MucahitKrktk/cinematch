using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CineMatch.Api.Infrastructure;

/// <summary>Text responses (pages, sitemaps, robots.txt) with a validator, so a repeat request can be answered with 304.</summary>
internal static class ConditionalContent
{
    public static IActionResult Create(ControllerBase controller, string body, string contentType, string cacheControl, int statusCode = StatusCodes.Status200OK)
    {
        var response = controller.Response;
        var etag = "\"" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body)), 0, 12).ToLowerInvariant() + "\"";
        response.Headers[HeaderNames.CacheControl] = cacheControl;
        response.Headers[HeaderNames.ETag] = etag;

        if (statusCode == StatusCodes.Status200OK && controller.Request.Headers.IfNoneMatch.Any(v => v is not null && v.Split(',').Select(t => t.Trim()).Contains(etag)))
            return controller.StatusCode(StatusCodes.Status304NotModified);

        return new ContentResult { Content = body, ContentType = contentType, StatusCode = statusCode };
    }
}
