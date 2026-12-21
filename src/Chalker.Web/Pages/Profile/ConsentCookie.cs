using System.Security.Cryptography;
using System.Text;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.DataProtection;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The state of a consent in progress (ADR 0058), one cookie per app, bound to the athlete who asked for it: protected
/// and time-limited by Data Protection for that app alone, HttpOnly, Secure, SameSite=Lax so that it comes back with
/// the top-level return. The state of one app never connects another (#862).
/// </summary>
internal static class ConsentCookie
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public static string Name(WearableApp app) => "__Host-chalker-" + app.Key;

    public static void Write(HttpContext context, IDataProtectionProvider protection, WearableApp app, Guid athlete, string state)
    {
        var value = Protector(protection, app).Protect($"{athlete}\n{state}", Lifetime);
        context.Response.Cookies.Append(Name(app), value, Options(Lifetime));
    }

    /// <summary>
    /// True when the cookie holds this state for this athlete and has not expired. The cookie is removed either way:
    /// a state is used once.
    /// </summary>
    public static bool Matches(HttpContext context, IDataProtectionProvider protection, WearableApp app, Guid athlete, string? state)
    {
        var cookie = context.Request.Cookies[Name(app)];
        context.Response.Cookies.Delete(Name(app), Options(null));
        if (string.IsNullOrEmpty(cookie) || string.IsNullOrEmpty(state))
        {
            return false;
        }

        string kept;
        try
        {
            kept = Protector(protection, app).Unprotect(cookie);
        }
        catch (CryptographicException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(kept), Encoding.UTF8.GetBytes($"{athlete}\n{state}"));
    }

    /// <summary>Withings keeps the purpose it had before Polar, so that a consent in progress at the deployment still holds.</summary>
    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider protection, WearableApp app) =>
        protection.CreateProtector($"Chalker.{app.Name}.ConsentState").ToTimeLimitedDataProtector();

    private static CookieOptions Options(TimeSpan? maxAge) => new()
    {
        Path = "/",
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        IsEssential = true,
        MaxAge = maxAge,
    };
}
