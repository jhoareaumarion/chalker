namespace Chalker.Domain;

/// <summary>Where the logbook of an athlete is (#1139, ADR 0066 section 5).</summary>
public enum LogbookPlace
{
    /// <summary>On the site, as for everyone until they switch.</summary>
    Site,

    /// <summary>In the app: the site still shows it, until the deletion.</summary>
    App,

    /// <summary>In the app, and what the site had is deleted (#1141).</summary>
    Deleted,

    /// <summary>In the app from the first day: the site never had one.</summary>
    Never,
}

/// <summary>What a request may change on the site, which being read only does not refuse to the same extent (#1139).</summary>
public enum SiteChange
{
    /// <summary>The logbook and the settings. Whatever is not said to be something else is this.</summary>
    Logbook,

    /// <summary>The reset of the account and the disconnection of an app: the right of whoever has not switched.</summary>
    OwnData,
}

/// <summary>What the site knows of an athlete's switch to the app (#1139).</summary>
public sealed partial class Athlete
{
    /// <summary>How long after a switch the site still shows the logbook (ADR 0066 section 5).</summary>
    public const int DaysBeforeDeletion = 30;

    /// <summary>
    /// Goes up with each change that the athlete makes on the site, never with what the site receives by itself. A copy of the
    /// logbook is up to date as long as it has not moved. Written by the save alone, in the transaction of the change.
    /// </summary>
    public long SiteRevision { get; private set; }

    /// <summary>When the app became the logbook. Also set, alone, for an athlete whom the app created.</summary>
    public DateTimeOffset? SwitchedAt { get; private set; }

    /// <summary>The backup named by the switch: the same request sent again is known by it.</summary>
    public Guid? SwitchBackupId { get; private set; }

    /// <summary>The first day on which the site may delete the logbook, in the athlete's zone on the day of the switch.</summary>
    public DateOnly? DeletionFrom { get; private set; }

    /// <summary>When the site deleted it (#1141).</summary>
    public DateTimeOffset? SiteDeletedAt { get; private set; }

    /// <summary>When the operator last undid a switch, and when that switch had been made.</summary>
    public DateTimeOffset? SwitchUndoneAt { get; private set; }

    public DateTimeOffset? UndoneSwitchedAt { get; private set; }

    /// <summary>When the athlete closed the message that says so.</summary>
    public DateTimeOffset? UndoSeenAt { get; private set; }

    /// <summary>When the operator invited them to the app: the site then speaks of it, on Android.</summary>
    public DateTimeOffset? AppInvitedAt { get; private set; }

    /// <summary>How many times, and when last, they answered « Plus tard » to that invitation.</summary>
    public short AppLaterCount { get; private set; }

    public DateTimeOffset? AppLaterAt { get; private set; }

    /// <summary>The day agreed with the operator from which the site is read only without a switch. Null: none.</summary>
    public DateOnly? ReadOnlyFrom { get; private set; }

    /// <summary>The day they last closed the message that announces it.</summary>
    public DateOnly? ReadOnlySeenOn { get; private set; }

    public LogbookPlace Logbook =>
        SwitchedAt is null ? LogbookPlace.Site
        : SiteDeletedAt is not null ? LogbookPlace.Deleted
        : DeletionFrom is null ? LogbookPlace.Never
        : LogbookPlace.App;

    /// <summary>
    /// Whether the site takes a change of them on this day of their calendar. A switch closes everything: the logbook is in
    /// the app, and a reset would erase its backups. An agreed date closes the logbook alone.
    /// </summary>
    public bool MayChange(SiteChange change, DateOnly today) =>
        SwitchedAt is null && (change == SiteChange.OwnData || !(ReadOnlyFrom <= today));

    /// <summary>The operator invites them to the app: the site speaks of it from then on.</summary>
    public void InviteToTheApp(DateTimeOffset now) => (AppInvitedAt, AppLaterCount, AppLaterAt) = (now, 0, null);

    /// <summary>The day agreed with the operator, or none any more.</summary>
    public void AgreeOnReadOnlyFrom(DateOnly? day) => (ReadOnlyFrom, ReadOnlySeenOn) = (day, null);

    /// <summary>An athlete whom the app creates: their logbook is there from the first day.</summary>
    public static Athlete FirstInTheApp(string issuer, string subject, string displayName, DateTimeOffset now)
    {
        var athlete = FirstSignIn(issuer, subject, displayName, now);
        athlete.SwitchedAt = now;
        return athlete;
    }

    /// <summary>« Plus tard » hides the invitation for that many days, and for good the last time.</summary>
    public const int LaterDays = 14;

    public const int LaterTimes = 3;

    /// <summary>How many days before it the agreed date is announced, and announced again.</summary>
    public const int FirstNoticeDays = 30;

    public const int LastNoticeDays = 7;

    /// <summary>The home page speaks of the app. Not with an agreed date, which it would contradict: « rien ne presse ».</summary>
    public bool ShowsInvitation(DateTimeOffset now) =>
        AppInvitedAt is not null && SwitchedAt is null && ReadOnlyFrom is null
        && AppLaterCount < LaterTimes && !(AppLaterAt?.AddDays(LaterDays) > now);

    /// <summary>The home page announces the agreed date: from 30 days before it until it is closed, and again from 7 days before.</summary>
    public bool AnnouncesReadOnly(DateOnly today)
    {
        if (SwitchedAt is not null || ReadOnlyFrom is not { } day || today >= day)
        {
            return false;
        }

        var from = day.AddDays(today >= day.AddDays(-LastNoticeDays) ? -LastNoticeDays : -FirstNoticeDays);
        return today >= from && !(ReadOnlySeenOn >= from);
    }

    /// <summary>The home page says once that the switch was undone.</summary>
    public bool TellsUndo => SwitchedAt is null && SwitchUndoneAt is not null && UndoSeenAt is null;

    /// <summary>
    /// The operator gives the logbook back to the site. It counts as a change: a request to switch made of an older copy,
    /// arriving late, is then refused. False, and nothing changes, unless the site still has a logbook to give back.
    /// </summary>
    public bool UndoSwitch(DateTimeOffset now)
    {
        if (Logbook != LogbookPlace.App)
        {
            return false;
        }

        (SwitchUndoneAt, UndoneSwitchedAt, UndoSeenAt) = (now, SwitchedAt, null);
        (SwitchedAt, SwitchBackupId, DeletionFrom) = (null, null, null);
        SiteRevision++;
        return true;
    }

    /// <summary>Whether the site may delete the logbook on this day of their calendar (#1141). A backup received since the switch is asked besides.</summary>
    public bool MayDelete(DateOnly today) => Logbook == LogbookPlace.App && DeletionFrom <= today;

    /// <summary>
    /// The site has deleted the logbook (#1141). The row stays, for the backups and the relay, with who they are, when they
    /// signed in, the dates of the switch, and their time zone, by which the rotation of the backups counts the days. All the
    /// rest goes back to what a new athlete has. False, and nothing changes, when the logbook may not be deleted.
    /// </summary>
    public bool DeleteFromSite(DateOnly today, DateTimeOffset now)
    {
        if (!MayDelete(today))
        {
            return false;
        }

        SiteDeletedAt = now;

        var blank = new Athlete(Id, Issuer, Subject, DisplayName, JoinedAt);
        SkillsetOrder = blank.SkillsetOrder;
        (DefaultBoxCm, DefaultDumbbellKg, DefaultKettlebellKg) = (blank.DefaultBoxCm, blank.DefaultDumbbellKg, blank.DefaultKettlebellKg);
        (CountdownSeconds, PartRestSeconds, BarKg) = (blank.CountdownSeconds, blank.PartRestSeconds, blank.BarKg);
        (WeeklyTarget, Sex, HeightCm, ShowsWeightWithPrs) = (blank.WeeklyTarget, blank.Sex, blank.HeightCm, blank.ShowsWeightWithPrs);
        (PolarSensor, GarminSensor) = (blank.PolarSensor, blank.GarminSensor);

        WearablesUserId = null;
        WithingsDisconnected();
        PolarDisconnected();
        GarminDisconnected();

        (AppInvitedAt, AppLaterCount, AppLaterAt, UndoSeenAt) = (null, 0, null, null);
        AgreeOnReadOnlyFrom(null);
        return true;
    }
}
