using Chalker.Web.Operations;

namespace Chalker.Web.Security;

/// <summary>Headers sent on every response of the application port (#22, ADR 0002).</summary>
internal static class SecurityHeaders
{
    /// <summary>Where Open Wearables sends an athlete to accept the access of Chalker.</summary>
    public const string WithingsConsent = "https://account.withings.com";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, ChalkerSettings settings)
    {
        // form-action must allow Keycloak: Chromium applies it to the redirect that follows the sign-out POST.
        // With Withings (ADR 0058), the POST of « Continuer vers Withings » is redirected to its consent page.
        var keycloak = settings.Auth.Authority.GetLeftPart(UriPartial.Authority);
        var withings = settings.Wearables is null ? "" : " " + WithingsConsent;
        var policy = string.Join("; ",
            "default-src 'self'",
            "script-src 'self'",
            "style-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "frame-ancestors 'none'",
            $"form-action 'self' {keycloak}{withings}");

        return app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.StrictTransportSecurity = "max-age=31536000";
                headers.XContentTypeOptions = "nosniff";
                headers.ContentSecurityPolicy = policy;
                headers["Referrer-Policy"] = "same-origin";
                headers.XFrameOptions = "DENY";
                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
