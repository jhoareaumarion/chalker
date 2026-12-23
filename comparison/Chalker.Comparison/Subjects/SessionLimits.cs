using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The limits of what is typed in a session.</summary>
internal sealed class SessionLimits : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("Session", new { of = "session" }, () => new { Session.NotesMaxLength, Session.MinRpe, Session.MaxRpe, Session.MaxDurationSeconds });
        yield return new("Session input", new { of = "input" }, () => new { SessionInput.MaxDurationSeconds, SessionInput.MaxParts, SessionInput.MaxTimeSeconds, SessionInput.MaxCount });
        yield return new("Lines and sets", new { of = "lines" }, () => new
        {
            PartMovement.MinIntervalSeconds,
            PartMovement.MaxIntervalSeconds,
            PartMovement.MinRestSeconds,
            PartMovement.MaxRestSeconds,
            StrengthPart.NoteMaxLength,
            StrengthSet.MinPercent,
            StrengthSet.MaxPercent,
        });
        yield return new("The duration of a session", new { of = "duration" }, () => new { DurationModel.Least, DurationModel.Most, DurationModel.Usual });
        yield return new("Reminders", new { of = "reminders" }, () => new { delay = (int)Session.ReminderDelay.TotalMilliseconds, expiry = (int)Session.ReminderExpiry.TotalMilliseconds });
    }
}
