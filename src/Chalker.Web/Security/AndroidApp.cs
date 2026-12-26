using Chalker.Web.Operations;

namespace Chalker.Web.Security;

/// <summary>
/// The Android app, for the pages that speak of it (#1139). On Android, by what the browser says of itself: one that hides it
/// is told nothing. Without the setting, nobody is.
/// </summary>
internal sealed class AndroidApp(ChalkerSettings settings, IHttpContextAccessor http)
{
    /// <summary>Where to get the app; null where the site does not speak of it.</summary>
    public Uri? Url => http.HttpContext?.Request.Headers.UserAgent.ToString().Contains("Android", StringComparison.Ordinal) == true ? settings.AndroidAppUrl : null;
}
