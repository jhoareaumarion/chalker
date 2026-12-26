namespace Chalker.Domain;

/// <summary>
/// A member of the Chalker group who has signed in at least once. Identified by the token's
/// issuer and subject only; email and username are never used to match an account.
/// </summary>
public sealed partial class Athlete
{
    public const int DisplayNameMaxLength = 200;

    public const int TimeZoneMaxLength = 64;

    private Athlete(Guid id, string issuer, string subject, string displayName, DateTimeOffset joinedAt)
    {
        Id = id;
        Issuer = issuer;
        Subject = subject;
        DisplayName = displayName;
        JoinedAt = joinedAt;
        LastSignInAt = joinedAt;
    }

    public Guid Id { get; private set; }

    public string Issuer { get; private set; }

    public string Subject { get; private set; }

    public string DisplayName { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset LastSignInAt { get; private set; }

    /// <summary>
    /// The IANA time zone that defines "now" and "today" for the athlete (#124). Null until they choose one: the
    /// configured zone applies.
    /// </summary>
    public string? TimeZone { get; private set; }

    /// <summary>Sessions, records and achievements already saved keep the dates and times entered (ADR 0018).</summary>
    public void ChooseTimeZone(string id) => TimeZone = id;

    /// <summary>The order of the skillset tiles on the home page, by skillset key. Null: the order of the tree.</summary>
    public string[]? SkillsetOrder { get; private set; }

    /// <summary>The skillsets in the athlete's order. One they never placed comes after, in the order of the tree.</summary>
    public IReadOnlyList<Skillset> InMyOrder(IReadOnlyList<Skillset> skillsets)
    {
        var order = SkillsetOrder ?? [];
        return [.. skillsets.OrderBy(f => Array.IndexOf(order, f.Key) is var at && at < 0 ? int.MaxValue : at)];
    }

    /// <summary>
    /// Swaps a skillset with its neighbour, before it (-1) or after it (1). Returns false and changes nothing when there
    /// is no such skillset or neighbour.
    /// </summary>
    public bool MoveSkillset(IReadOnlyList<Skillset> skillsets, string key, int step)
    {
        var keys = InMyOrder(skillsets).Select(f => f.Key).ToList();
        var from = keys.IndexOf(key);
        var to = from + step;
        if (step is not (-1 or 1) || from < 0 || to < 0 || to >= keys.Count)
        {
            return false;
        }

        (keys[from], keys[to]) = (keys[to], keys[from]);
        SkillsetOrder = [.. keys];
        return true;
    }

    /// <summary>The box height a new box quantity starts with (#98), one of <see cref="Standards.BoxCm"/>.</summary>
    public decimal DefaultBoxCm { get; private set; } = Standards.DefaultBoxCm;

    /// <summary>The dumbbell a new dumbbell load starts with (#98), one of <see cref="Standards.DumbbellKg"/>.</summary>
    public decimal DefaultDumbbellKg { get; private set; } = Standards.DefaultDumbbellKg;

    /// <summary>The kettlebell a new kettlebell load starts with (#98), one of <see cref="Standards.KettlebellKg"/>.</summary>
    public decimal DefaultKettlebellKg { get; private set; } = Standards.DefaultKettlebellKg;

    /// <summary>The athlete's default for a standard list (#98).</summary>
    public decimal DefaultFor(StandardKind kind) => kind switch
    {
        StandardKind.Box => DefaultBoxCm,
        StandardKind.Dumbbell => DefaultDumbbellKg,
        _ => DefaultKettlebellKg,
    };

    /// <summary>How long the get-ready countdown of a run lasts, in seconds (#267).</summary>
    public short CountdownSeconds { get; private set; } = Countdowns[0];

    /// <summary>The countdowns the athlete can choose.</summary>
    public static readonly IReadOnlyList<short> Countdowns = [3, 5];

    public bool ChooseCountdown(short seconds)
    {
        if (!Countdowns.Contains(seconds))
        {
            return false;
        }

        CountdownSeconds = seconds;
        return true;
    }

    /// <summary>How long the rest between two parts of a run lasts, in seconds (#332).</summary>
    public short PartRestSeconds { get; private set; } = RenfoPlanner.SetupSeconds;

    /// <summary>The rests between parts the athlete can choose.</summary>
    public static readonly IReadOnlyList<short> PartRests = [60, RenfoPlanner.SetupSeconds, 180, 300];

    public bool ChoosePartRest(short seconds)
    {
        if (!PartRests.Contains(seconds))
        {
            return false;
        }

        PartRestSeconds = seconds;
        return true;
    }

    /// <summary>The number of sessions the athlete aims at each week (#613), 1 to 7. Null: no target.</summary>
    public short? WeeklyTarget { get; private set; }

    /// <summary>Sets the weekly target, or clears it with null. Returns false and changes nothing outside 1 to 7.</summary>
    public bool ChooseWeeklyTarget(int? target)
    {
        if (target is < Regularity.MinTarget or > Regularity.MaxTarget)
        {
            return false;
        }

        WeeklyTarget = (short?)target;
        return true;
    }

    /// <summary>The weight of the bar the athlete loads (#333), in kg.</summary>
    public short BarKg { get; private set; } = Bars[0];

    /// <summary>The bars the athlete can choose, the usual one first (#340 adds 10 kg).</summary>
    public static readonly IReadOnlyList<short> Bars = [20, 15, 10];

    public bool ChooseBar(short kg)
    {
        if (!Bars.Contains(kg))
        {
            return false;
        }

        BarKg = kg;
        return true;
    }

    /// <summary>« Homme » or « Femme » (#707, ADR 0047), asked in the onboarding and shown in Profil. Null until the athlete chooses.</summary>
    public Sex? Sex { get; private set; }

    public void ChooseSex(Sex sex) => Sex = sex;

    /// <summary>The heights accepted, in whole centimetres (#828, ADR 0057): there to catch a typing error.</summary>
    public const int MinHeightCm = 100;

    public const int MaxHeightCm = 250;

    /// <summary>The athlete's height, one value without a date (ADR 0057). Null until given.</summary>
    public short? HeightCm { get; private set; }

    /// <summary>Sets the height, or removes it with null. Returns false and changes nothing out of bounds.</summary>
    public bool ChooseHeight(int? cm)
    {
        if (cm is < MinHeightCm or > MaxHeightCm)
        {
            return false;
        }

        HeightCm = (short?)cm;
        return true;
    }

    /// <summary>
    /// The athlete's user in Open Wearables (ADR 0058): created on the first connection to Withings or Polar, or written by the
    /// operator for a user created in its portal. Null until then; kept after a disconnection.
    /// </summary>
    public Guid? WearablesUserId { get; private set; }

    /// <summary>
    /// When Withings was connected, or first seen connected (ADR 0058). Cleared by « Déconnecter »: Open Wearables says
    /// <c>revoked</c> for a lost access and a disconnection alike, and this tells them apart.
    /// </summary>
    public DateTimeOffset? WithingsConnectedAt { get; private set; }

    public void WithingsConnected(DateTimeOffset now) => WithingsConnectedAt = now;

    /// <summary>A new connection brings the whole history in again (ADR 0059): the next one asks for it anew.</summary>
    public void WithingsDisconnected()
    {
        WithingsConnectedAt = null;
        WithingsHistoryAskedAt = null;
        WithingsHistoryReadAt = null;
    }

    /// <summary>
    /// Whether the athlete's weight shows beside their records (#890, ADR 0059): the ratios on the lift page, after a PR
    /// and in a PR session. On by default; the weight itself stays in Profil either way.
    /// </summary>
    public bool ShowsWeightWithPrs { get; private set; } = true;

    public void ShowWeightWithPrs(bool shown) => ShowsWeightWithPrs = shown;

    /// <summary>
    /// When Chalker asked Open Wearables to fetch every weigh-in Withings holds (#889, ADR 0059). Null until asked, and
    /// again when Open Wearables could not fetch them, so that the next pass asks again.
    /// </summary>
    public DateTimeOffset? WithingsHistoryAskedAt { get; private set; }

    /// <summary>When Chalker read that whole history, once (#889, ADR 0059). Null until then.</summary>
    public DateTimeOffset? WithingsHistoryReadAt { get; private set; }

    /// <summary>When Polar was connected, or first seen connected (#862): the same rule as <see cref="WithingsConnectedAt"/>.</summary>
    public DateTimeOffset? PolarConnectedAt { get; private set; }

    public void PolarConnected(DateTimeOffset now) => PolarConnectedAt = now;

    public void PolarDisconnected() => PolarConnectedAt = null;

    /// <summary>
    /// The heart rate sensor the athlete says their Polar workouts are measured with (#904, ADR 0061 section 3):
    /// <see cref="Workout.Chest"/> or <see cref="Workout.Wrist"/>; null leaves it to the inference. It applies to every
    /// Polar workout, past ones included, and is kept when Polar is disconnected.
    /// </summary>
    public string? PolarSensor { get; private set; }

    /// <summary>When Garmin was connected, or first seen connected (#948, ADR 0062): the same rule as <see cref="WithingsConnectedAt"/>.</summary>
    public DateTimeOffset? GarminConnectedAt { get; private set; }

    public void GarminConnected(DateTimeOffset now) => GarminConnectedAt = now;

    public void GarminDisconnected() => GarminConnectedAt = null;

    /// <summary>The same as <see cref="PolarSensor"/>, for Garmin workouts (ADR 0062 section 3); null is an unknown source, as nothing tells it.</summary>
    public string? GarminSensor { get; private set; }

    /// <summary>The same as <see cref="ChoosePolarSensor"/>, for Garmin.</summary>
    public bool ChooseGarminSensor(string? sensor)
    {
        if (sensor is not (null or Workout.Chest or Workout.Wrist))
        {
            return false;
        }

        GarminSensor = sensor;
        return true;
    }

    /// <summary>False, and nothing changes, for anything but <see cref="Workout.Chest"/>, <see cref="Workout.Wrist"/> or null.</summary>
    public bool ChoosePolarSensor(string? sensor)
    {
        if (sensor is not (null or Workout.Chest or Workout.Wrist))
        {
            return false;
        }

        PolarSensor = sensor;
        return true;
    }

    /// <summary>
    /// Sets the three defaults (#98). Returns false and changes nothing when one is not a standard value. Logged
    /// sessions keep their own values.
    /// </summary>
    public bool ChooseDefaults(decimal boxCm, decimal dumbbellKg, decimal kettlebellKg)
    {
        if (!Standards.BoxCm.Contains(boxCm) || !Standards.DumbbellKg.Contains(dumbbellKg) || !Standards.KettlebellKg.Contains(kettlebellKg))
        {
            return false;
        }

        (DefaultBoxCm, DefaultDumbbellKg, DefaultKettlebellKg) = (boxCm, dumbbellKg, kettlebellKg);
        return true;
    }

    public static Athlete FirstSignIn(string issuer, string subject, string displayName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        return new Athlete(Guid.CreateVersion7(now), issuer, subject, Truncate(displayName), now);
    }

    public void SignedInAgain(string displayName, DateTimeOffset now)
    {
        DisplayName = Truncate(displayName);
        LastSignInAt = now;
    }

    /// <summary>The <c>name</c> claim, falling back to <c>preferred_username</c>, then to the subject.</summary>
    public static string ChooseDisplayName(string? name, string? preferredUsername, string subject) =>
        !string.IsNullOrWhiteSpace(name) ? name.Trim()
        : !string.IsNullOrWhiteSpace(preferredUsername) ? preferredUsername.Trim()
        : subject;

    private static string Truncate(string displayName) =>
        displayName.Length <= DisplayNameMaxLength ? displayName : displayName[..DisplayNameMaxLength];
}
