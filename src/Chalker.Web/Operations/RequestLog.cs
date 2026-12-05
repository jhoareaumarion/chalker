using System.Diagnostics;
using Chalker.Web.Auth;

namespace Chalker.Web.Operations;

/// <summary>
/// One log line per request (ADR 0011): method, route template, status, duration, athlete id, trace id.
/// Never the path's query, a cookie, a token or a session identifier.
/// </summary>
internal static class RequestLog
{
    public static IApplicationBuilder UseRequestLog(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            var template = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
            var route = template is null ? "(no route)" : "/" + template.TrimStart('/');
            context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Request").LogInformation(
                "{Method} {Route} answered {Status} in {DurationMs} ms (athlete {AthleteId}, trace {TraceId})",
                context.Request.Method,
                route,
                context.Response.StatusCode,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                context.User.AthleteId(),
                Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
        }
    });
}
