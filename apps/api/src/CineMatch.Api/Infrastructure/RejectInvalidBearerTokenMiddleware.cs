using Microsoft.Net.Http.Headers;

namespace CineMatch.Api.Infrastructure;

/// <summary>
/// A request that presents a bearer token which fails validation (expired, forged) gets 401 even on
/// anonymous endpoints, instead of being silently served as a guest. Lets clients refresh and retry (RFC 6750 §3.1).
/// </summary>
internal sealed class RejectInvalidBearerTokenMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        var presentedBearer = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

        if (presentedBearer && context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer error=\"invalid_token\"";
            return Task.CompletedTask;
        }

        return next(context);
    }
}
