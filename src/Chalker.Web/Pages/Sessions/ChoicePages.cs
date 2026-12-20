namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The two pages of choice of « Nouvelle séance » (#704, ADR 0052) and where their back arrow leads: the home page, or the
/// sessions list when its own button opened them, which <c>?from=sessions</c> says from one page to the next.
/// </summary>
internal static class ChoicePages
{
    /// <summary>« Quel type de séance ? ».</summary>
    public const string Kind = "/sessions/choose";

    /// <summary>« Quel WOD ? ».</summary>
    public const string Wod = "/sessions/choose/wod";

    /// <summary>« Libre »: the steps of « WOD libre » (#748, ADR 0053).</summary>
    public const string Steps = "/sessions/new/steps";

    /// <summary>« Renfo libre »: the same steps, opened on a Renfo (#795). The script reads the address, whose copy offline is that of the steps.</summary>
    public const string Renfo = Steps + "?type=accessory";

    /// <summary>The athlete came from the sessions list. Any other value counts as the home page.</summary>
    public static bool FromSessions(this HttpRequest request) => request.Query["from"] == "sessions";

    /// <summary>The address of a next or previous step, saying where the athlete came from as this one does.</summary>
    public static string Carry(this HttpRequest request, string url) =>
        request.FromSessions() ? $"{url}{(url.Contains('?', StringComparison.Ordinal) ? '&' : '?')}from=sessions" : url;
}
