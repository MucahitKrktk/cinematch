using Microsoft.Extensions.Configuration;

namespace CineMatch.Api.Infrastructure;

/// <summary>
/// What must be true of the configuration before a deployed API accepts traffic. Checked at startup outside Development/Testing:
/// <see cref="Result.Errors"/> stop the host (a half-configured production is worse than one that does not start),
/// <see cref="Result.Warnings"/> are logged. Pure over <see cref="IConfiguration"/>, so it is unit-tested.
/// </summary>
public static class ProductionConfiguration
{
    public sealed record Result(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);

    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "::1", "[::1]"];

    public static Result Evaluate(IConfiguration c)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        // ---- public address (reset links, cookie/https consistency)
        var publicUrl = c["Account:PublicWebUrl"];
        Uri? web = null;
        if (string.IsNullOrWhiteSpace(publicUrl) || !Uri.TryCreate(publicUrl, UriKind.Absolute, out web) || web.Scheme is not ("http" or "https"))
            errors.Add("Account:PublicWebUrl (APP_PUBLIC_URL) must be the public http(s) address of the web app: password-reset links are built from it.");
        var isHttps = web?.Scheme == Uri.UriSchemeHttps;
        var isLocal = web is not null && LocalHosts.Contains(web.Host);
        if (web is not null && !isHttps) warnings.Add("Account:PublicWebUrl is not https: fine for a local smoke run, not for a public deployment.");
        if (isHttps && isLocal) errors.Add("Account:PublicWebUrl is an https address on localhost: it cannot be a real deployment address.");

        // ---- cookies
        var secure = c.GetValue("AuthCookie:Secure", true);
        if (!secure && isHttps) errors.Add("AuthCookie:Secure is false while the site is served over https: the refresh cookie would be allowed over plain HTTP.");
        if (!secure && !isHttps) warnings.Add("AuthCookie:Secure is false: the refresh-token cookie may be sent over plain HTTP. Use it only for local non-HTTPS setups.");

        // ---- reverse proxy
        var networks = c.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
        if (networks.Length == 0 && isHttps)
            errors.Add("ForwardedHeaders:KnownNetworks is empty on a public deployment: behind the proxy every client would share one address in the per-IP rate limits (login lockouts for everyone).");
        else if (networks.Length == 0)
            warnings.Add("ForwardedHeaders:KnownNetworks is not configured: behind a reverse proxy every client shares the proxy's address in per-IP rate limits and logs.");

        // ---- JWT
        var key = c["Jwt:SigningKey"] ?? "";
        if (key.Distinct().Count() < 10)
            errors.Add("Jwt:SigningKey (JWT_SIGNING_KEY) is a placeholder: it needs at least 10 distinct characters; generate one with `openssl rand -base64 48`.");

        // ---- CORS
        var origins = c.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (origins.Any(o => o.Trim() == "*")) errors.Add("Cors:AllowedOrigins contains \"*\": list the exact web origin(s) (or leave it empty when the proxy serves SPA and API from one origin).");
        if (isHttps && origins.Any(o => o.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !LocalHosts.Any(h => o.Contains(h, StringComparison.OrdinalIgnoreCase))))
            warnings.Add("Cors:AllowedOrigins lists a plain-http origin on an https deployment.");

        // ---- e-mail
        var emailHost = c["Email:Host"];
        var emailFrom = c["Email:FromAddress"];
        if (string.IsNullOrWhiteSpace(emailHost) != string.IsNullOrWhiteSpace(emailFrom))
            errors.Add("E-mail is half configured: Email:Host and Email:FromAddress must be set together (or both left empty to disable mail).");
        else if (string.IsNullOrWhiteSpace(emailHost))
            warnings.Add("E-mail is not configured: password-reset and password-changed mails are dropped (forgot-password still answers 202).");
        else if (!c.GetValue("Email:UseTls", true))
            warnings.Add("Email:UseTls is false: mail credentials and reset links would cross the network in clear text.");

        // ---- catalog
        var tmdbConfigured = !string.IsNullOrWhiteSpace(c["Tmdb:ReadAccessToken"]) || !string.IsNullOrWhiteSpace(c["Tmdb:ApiKey"]);
        var devCatalog = c.GetValue("Catalog:AllowDevelopmentCatalog", false);
        if (devCatalog && isHttps && !tmdbConfigured)
            errors.Add("Catalog:AllowDevelopmentCatalog is true on a public deployment: it would serve 30 built-in sample titles. Set TMDB credentials and CATALOG_ALLOW_DEVELOPMENT=false.");
        else if (!tmdbConfigured && !devCatalog)
            warnings.Add("TMDB credentials are not configured: the catalog is not synced and \"Nerede izlenir?\" is unavailable.");

        // ---- database
        if (c.GetValue("Database:ApplyMigrationsOnStartup", false))
            warnings.Add("Database:ApplyMigrationsOnStartup is true: migrations run when the API starts. Fine for a single instance; with several replicas run them as a deploy step.");

        // ---- shadow rollout must be a deliberate act
        if (c.GetValue("Recommendations:Shadow:Enabled", false))
            warnings.Add($"Recommendations:Shadow is ENABLED (sample rate {c["Recommendations:Shadow:SampleRate"] ?? "default"}): V2 runs beside V1 for that share of users.");

        return new Result(errors, warnings);
    }
}
