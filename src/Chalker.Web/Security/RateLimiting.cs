using System.Threading.RateLimiting;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.HttpOverrides;

namespace Chalker.Web.Security;

/// <summary>
/// At most Chalker__RateLimit__RequestsPerSecond requests per second per client address, then 429 (#22).
/// The client address comes from X-Forwarded-For only when the request comes from a trusted proxy.
/// </summary>
internal static class RateLimiting
{
    public static void AddChalkerRateLimiting(this IServiceCollection services, ChalkerSettings settings)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.RequestsPerSecond,
                        Window = TimeSpan.FromSeconds(1),
                        QueueLimit = 0,
                    }));
            o.OnRejected = (context, _) =>
            {
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Security")
                    .LogWarning("Rate limit exceeded");
                return ValueTask.CompletedTask;
            };
        });
    }

    public static IApplicationBuilder UseTrustedForwardedFor(this IApplicationBuilder app, ChalkerSettings settings)
    {
        if (settings.TrustedProxies.Count == 0)
        {
            return app;
        }

        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var network in settings.TrustedProxies)
        {
            options.KnownIPNetworks.Add(network);
        }

        return app.UseForwardedHeaders(options);
    }
}
