using Microsoft.AspNetCore.Antiforgery;

namespace Chalker.Web.Security;

/// <summary>
/// ASP.NET Core 11's header-based protection (Sec-Fetch-Site, Origin) applied to every state-changing
/// request. The framework's own middleware only covers endpoints with antiforgery metadata, which
/// Razor Pages do not carry, so Chalker calls it here. A refusal is the same 403 as a missing token (#22).
/// </summary>
internal static class CrossSiteRequests
{
    public static IApplicationBuilder UseCrossSiteRequestRefusal(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var method = context.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method) && !HttpMethods.IsTrace(method))
        {
            var result = await context.RequestServices.GetRequiredService<ICsrfProtection>().ValidateAsync(context);
            if (!result.IsAllowed)
            {
                context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Security")
                    .LogWarning("Cross-site request refused");
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }

        await next(context);
    });
}
