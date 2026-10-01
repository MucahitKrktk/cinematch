using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CineMatch.Infrastructure.Auth;
using CineMatch.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace CineMatch.Api.Infrastructure;

internal static class ApiServiceCollectionExtensions
{
    private const string CorsSection = "Cors:AllowedOrigins";

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddControllers()
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                // Malformed JSON yields a generic message instead of serializer internals (CLR type names, positions).
                o.AllowInputFormatterExceptionMessages = false;
            });

        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
            ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddCors(o => o.AddDefaultPolicy(policy => policy
            .WithOrigins(configuration.GetSection(CorsSection).Get<string[]>() ?? [])
            .AllowAnyHeader()
            .AllowAnyMethod()));

        AddForwardedHeaders(services, configuration);
        AddAuthRateLimits(services, configuration);

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database")
            .AddCheck<CatalogHealthCheck>("catalog")
            .AddCheck<OperationalHealthCheck>("operations");
        services.AddOptions<ObservabilityOptions>().Bind(configuration.GetSection(ObservabilityOptions.SectionName));
        // A hung dependency must turn /health Unhealthy quickly instead of hanging the probe.
        services.Configure<HealthCheckServiceOptions>(o =>
        {
            foreach (var registration in o.Registrations) registration.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddOptions<AuthCookieOptions>()
            .Bind(configuration.GetSection(AuthCookieOptions.SectionName))
            .Validate(o => o.SameSite != SameSiteMode.None || o.Secure, "SameSite=None requires a Secure cookie.")
            .ValidateOnStart();
        services.AddSingleton<RefreshTokenCookie>();

        AddJwtAuthentication(services);
        AddSwagger(services);
        return services;
    }

    /// <summary>
    /// Behind the reverse proxy every request arrives from the proxy; the client address (used by the per-IP rate
    /// limits and logs) comes from X-Forwarded-For, trusted only from the configured proxy networks (plus loopback).
    /// With nothing configured, forwarded headers are ignored and the socket address is used.
    /// </summary>
    private static void AddForwardedHeaders(IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1; // only the entry appended by our own proxy; client-supplied values to its left are ignored
            foreach (var cidr in networks)
            {
                var parts = cidr.Split('/', 2);
                if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var prefix) || !int.TryParse(parts[1], out var length))
                    throw new InvalidOperationException($"Invalid ForwardedHeaders:KnownNetworks entry '{cidr}'.");
                o.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, length));
            }
        });
    }

    private static void AddAuthRateLimits(IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>() ?? new();

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (context, cancellationToken) =>
            {
                // Same RFC 7807 shape as every other error, plus a hint for when to retry (fixed one-minute windows).
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Too many requests", Detail = "Please wait a moment and try again." },
                });
            };
            o.AddPolicy(AuthRateLimitOptions.CredentialsPolicy, http => PerIp(http, limits.CredentialsPermitLimit));
            o.AddPolicy(AuthRateLimitOptions.RefreshPolicy, http => PerIp(http, limits.RefreshPermitLimit));
            o.AddPolicy(AuthRateLimitOptions.DecisionPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = limits.DecisionPermitLimit, Window = TimeSpan.FromMinutes(1) }));
        });

        static RateLimitPartition<string> PerIp(HttpContext http, int permitLimit) =>
            RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1) });
    }

    private static void AddJwtAuthentication(IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt),
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                };
            });
        services.AddAuthorization();
    }

    private static void AddSwagger(IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo { Title = "CineMatch API", Version = "v1" });
            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
            };
            o.AddSecurityDefinition("Bearer", scheme);
            o.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = [] });
        });
    }
}
