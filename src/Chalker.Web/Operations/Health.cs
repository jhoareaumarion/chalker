using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// The whole of the management port: /healthz and /readyz, and nothing else. These paths do not exist
/// on the application port.
/// </summary>
internal static class Health
{
    public static async Task Handle(HttpContext context)
    {
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        switch (context.Request.Path.Value)
        {
            case "/healthz":
                await context.Response.WriteAsync("ok", context.RequestAborted);
                break;
            case "/readyz":
                var ready = await IsDatabaseReady(context);
                context.Response.StatusCode = ready ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsync(ready ? "ready" : "not ready", context.RequestAborted);
                break;
            default:
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                break;
        }
    }

    private static async Task<bool> IsDatabaseReady(HttpContext context)
    {
        var db = context.RequestServices.GetRequiredService<ChalkerDbContext>();
        try
        {
            var pending = await db.Database.GetPendingMigrationsAsync(context.RequestAborted);
            return !pending.Any();
        }
#pragma warning disable CA1031 // Any failure to reach the database means "not ready".
        catch (Exception e)
#pragma warning restore CA1031
        {
            context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(Health))
                .LogWarning("Readiness check failed: {Error}", e.GetType().Name);
            return false;
        }
    }
}
