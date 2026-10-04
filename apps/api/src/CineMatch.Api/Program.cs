using CineMatch.Api.Infrastructure;
using CineMatch.Application;
using CineMatch.Application.Abstractions;
using CineMatch.Infrastructure;
using CineMatch.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Structured logs: JSON lines outside Development, readable console locally.
builder.Logging.ClearProviders();
if (builder.Environment.IsDevelopment())
    builder.Logging.AddSimpleConsole(o => { o.IncludeScopes = true; o.SingleLine = true; o.UseUtcTimestamp = true; });
else
    builder.Logging.AddJsonConsole(o => { o.IncludeScopes = true; o.UseUtcTimestamp = true; });

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration, builder.Environment)
    .AddApi(builder.Configuration);

var app = builder.Build();

// Deployed environments must be configured on purpose: critical gaps stop the host, softer ones are logged (never silently).
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    var readiness = ProductionConfiguration.Evaluate(app.Configuration);
    foreach (var warning in readiness.Warnings) app.Logger.LogWarning("Configuration: {Warning}", warning);
    if (readiness.Errors.Count > 0)
    {
        foreach (var error in readiness.Errors) app.Logger.LogCritical("Configuration: {Error}", error);
        throw new InvalidOperationException("Startup configuration is not safe for this environment:" + Environment.NewLine + " - " + string.Join(Environment.NewLine + " - ", readiness.Errors));
    }
}

app.UseForwardedHeaders();
app.UseMiddleware<NoIndexMiddleware>();
// Outside the exception handler, so a 500 it writes is counted too. /health is excluded: its own 503 is the signal, not a failure to count.
app.Use(async (context, next) =>
{
    await next();
    if (context.Response.StatusCode >= 500 && !context.Request.Path.StartsWithSegments("/health"))
        context.RequestServices.GetRequiredService<IOperationalSignals>().Record(OperationalSignal.Http5xx);
});
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseMiddleware<RejectInvalidBearerTokenMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });

await app.Services.InitializeDatabaseAsync();
await app.RunAsync();

public partial class Program;
