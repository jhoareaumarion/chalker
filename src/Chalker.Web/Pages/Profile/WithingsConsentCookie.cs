using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The state of a Withings consent in progress (ADR 0058), bound to the athlete who asked for it: protected and
/// time-limited by Data Protection, HttpOnly, Secure, SameSite=Lax so that it comes back with the top-level return.
/// </summary>
internal static class WithingsConsentCookie
{
    public const string Name = "__Host-chalker-withings";

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private const string Purpose = "Chalker.Withings.ConsentState";

    public static void Write(HttpContext context, IDataProtectionProvider protection, Guid athlete, string state)
    {
        var value = Protector(protection).Protect($"{athlete}\n{state}", Lifetime);
        context.Response.Cookies.Append(Name, value, Options(Lifetime));
    }

    /// <summary>
    /// True when the cookie holds this state for this athlete and has not expired. The cookie is removed either way:
    /// a state is used once.
    /// </summary>
    public static bool Matches(HttpContext context, IDataProtectionProvider protection, Guid athlete, string? state)
    {
        var cookie = context.Request.Cookies[Name];
        context.Response.Cookies.Delete(Name, Options(null));
        if (string.IsNullOrEmpty(cookie) || string.IsNullOrEmpty(state))
        {
            return false;
        }

        string kept;
        try
        {
            kept = Protector(protection).Unprotect(cookie);
        }
        catch (CryptographicException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(kept), Encoding.UTF8.GetBytes($"{athlete}\n{state}"));
    }

    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider protection) =>
        protection.CreateProtector(Purpose).ToTimeLimitedDataProtector();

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
