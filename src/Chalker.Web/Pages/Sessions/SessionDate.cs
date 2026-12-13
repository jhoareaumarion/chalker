using System.Globalization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A session has no title (#79): its date, in the given format and with a capital first letter, and its time ("Jeudi 3
/// décembre 2026 · 18:30", #122) are what name it in the list and on the delete confirmation.
/// </summary>
public static class SessionDate
{
    public static string Heading(DateOnly date, TimeOnly time, string format) =>
        $"{Heading(date, format)} · {Time(time)}";

    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Heading(DateOnly date, string format)
    {
        var text = date.ToString(format, CultureInfo.CurrentCulture);
        return text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
    }
}
