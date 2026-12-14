using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A session told in a line, when the athlete chooses between two versions of it (#200).</summary>
internal static class SessionSummary
{
    /// <summary>The date, then each part with what it holds and its score, then the notes.</summary>
    public static string Of(Session session, IStringLocalizer<Resources.Common> common, PartText text) => string.Join(" · ", new[] { SessionDate.Heading(session.PerformedOn, session.PerformedAt, common["Date.WithWeekday"]) }
        .Concat(session.Parts.OrderBy(p => p.Position).Select(p => string.Join(", ", new[] { text.Title(p) }.Concat(text.Contents(p)).Append(text.Score(p)).Where(said => !string.IsNullOrEmpty(said)))))
        .Append(session.Notes)
        .Where(said => !string.IsNullOrEmpty(said)));
}
