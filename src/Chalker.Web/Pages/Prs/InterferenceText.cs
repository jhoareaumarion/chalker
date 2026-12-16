using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>The words of an interference (#546): « Gêne Back squat », « Peut gêner Deadlift », and the reason, from the resource file.</summary>
internal static class InterferenceText
{
    /// <summary>« Gêne Back squat » or « Peut gêner Back squat ».</summary>
    public static string Of(IStringLocalizer<Resources.Prs> t, Interference interference, string other) =>
        t[interference.Level == InterferenceLevel.Strong ? "Interference.Strong" : "Interference.Moderate", other].Value;

    /// <summary>The reason as a sentence without its end: « c’est le même mouvement, un squat ».</summary>
    public static string Reason(IStringLocalizer<Resources.Prs> t, Interference interference) =>
        t[$"Interference.Reason.{interference.Reason}", interference.Container ?? ""].Value;

    /// <summary>The line a chosen lift shows for another: « Peut gêner Deadlift : les deux font travailler les hanches et le bas du dos ».</summary>
    public static string Why(IStringLocalizer<Resources.Prs> t, Interference interference, string other) =>
        t["Interference.Why", Of(t, interference, other), Reason(t, interference)].Value;
}
