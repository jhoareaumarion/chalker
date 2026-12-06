using System.Globalization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A session has no title (#79): its date, in the given format and with a capital first letter ("Jeudi 3 décembre
/// 2026"), is what heads it on its page, in the list and on the delete confirmation.
/// </summary>
public static class SessionDate
{
    public static string Heading(DateOnly date, string format)
    {
        var text = date.ToString(format, CultureInfo.CurrentCulture);
        return text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
    }
}
