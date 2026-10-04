using CineMatch.Api.Infrastructure;
using CineMatch.Application.Seo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>
/// The public title pages: <c>/film/{slug}-{id}</c> and <c>/dizi/{slug}-{id}</c> (and the old <c>/movie/{id}</c>). The web proxy
/// sends these paths here; the answer is the web app's own entry document with this title's head, so the single-page app runs
/// exactly as before while crawlers and link previews already find the metadata. Unknown titles are a real 404.
/// </summary>
[ApiController]
[AllowAnonymous]
public sealed class PublicPagesController(IMediaPageService pages, IIndexHtmlTemplate template) : ControllerBase
{
    private const string Html = "text/html; charset=utf-8";

    [HttpGet("film/{slugAndId}")]
    [HttpHead("film/{slugAndId}")]
    [HttpGet("dizi/{slugAndId}")]
    [HttpHead("dizi/{slugAndId}")]
    [HttpGet("movie/{slugAndId}")]
    [HttpHead("movie/{slugAndId}")]
    public async Task<IActionResult> Media(string slugAndId, CancellationToken cancellationToken)
    {
        var result = await pages.ResolveAsync(slugAndId, Request.Path.Value ?? "", cancellationToken);

        if (result is MediaPageResult.Redirect redirect)
        {
            Response.Headers.CacheControl = "public, max-age=3600";
            return new RedirectResult(redirect.Path + Request.QueryString.Value, permanent: true);
        }

        var html = await template.GetAsync(cancellationToken);
        if (html is null)
        {
            Response.Headers.RetryAfter = "30";
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        switch (result)
        {
            case MediaPageResult.Found found:
                if (!found.Head.Indexable) Response.Headers["X-Robots-Tag"] = "noindex, follow";
                return ConditionalContent.Create(this, SeoHtml.Render(html, found.Head), Html, "no-cache");
            default:
                Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                return ConditionalContent.Create(this, SeoHtml.RenderNotFound(html), Html, "no-cache", StatusCodes.Status404NotFound);
        }
    }
}
