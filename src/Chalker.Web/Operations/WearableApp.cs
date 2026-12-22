using System.Linq.Expressions;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>What an athlete did not let a connected app send.</summary>
[Flags]
internal enum MissingAccess
{
    None = 0,
    Activities = 1,
    Health = 2,
    Both = Activities | Health,
}

/// <summary>
/// An app connected through Open Wearables (ADR 0058, #862, #948): Withings, Polar or Garmin. The connection works the same for all:
/// one Open Wearables user per athlete, a consent page of the provider, a return through Chalker, and a column that
/// tells a lost access from a disconnection on purpose. Which ones are offered is a setting (<see cref="WearablesSettings.Apps"/>).
/// </summary>
/// <param name="Key">The provider's name in Open Wearables and in Chalker's addresses: <c>/profile/{Key}/connect</c>.</param>
/// <param name="Name">The brand, also the prefix of its texts in <c>Profile.fr.resx</c>.</param>
/// <param name="ConsentOrigins">Every origin the consent goes through, from the first redirect to the last page: each is allowed as a <c>form-action</c>, because the browser checks the whole redirect chain.</param>
/// <param name="Icon">Its logo under <c>wwwroot</c>; null shows its initial.</param>
/// <param name="ConnectedAt">The athlete's column that remembers the connection.</param>
internal sealed record WearableApp(string Key, string Name, IReadOnlyList<string> ConsentOrigins, string? Icon, Expression<Func<Athlete, DateTimeOffset?>> ConnectedAt)
{
    public static readonly WearableApp Withings = new("withings", "Withings", ["https://account.withings.com"], "assets/withings.png", a => a.WithingsConnectedAt);

    // flow.polar.com redirects to auth.polar.com (authorize, then login): without it the browser blocks the redirect (#876).
    public static readonly WearableApp Polar = new("polar", "Polar", ["https://flow.polar.com", "https://auth.polar.com"], "assets/polar.png", a => a.PolarConnectedAt);

    // connect.garmin.com redirects to sso.garmin.com for the sign-in (seen on 2026-12-22, #948).
    public static readonly WearableApp Garmin = new("garmin", "Garmin", ["https://connect.garmin.com", "https://sso.garmin.com"], "assets/garmin.png", a => a.GarminConnectedAt);

    public static readonly IReadOnlyList<WearableApp> All = [Withings, Polar, Garmin];

    /// <summary>The apps that record workouts, proposed to done sessions (#902, ADR 0061): another one is added here. Garmin's are not read yet (#950).</summary>
    public static readonly IReadOnlyList<WearableApp> Watches = [Polar];

    /// <summary>The route constraint of the connection pages: one of the keys.</summary>
    public const string RouteConstraint = "regex(^(withings|polar|garmin)$)";

    private readonly Func<Athlete, DateTimeOffset?> _connectedAt = ConnectedAt.Compile();

    public static WearableApp? Find(string? key) => All.FirstOrDefault(a => a.Key == key);

    public DateTimeOffset? ConnectedAtOf(Athlete athlete) => _connectedAt(athlete);

    public void Connected(Athlete athlete, DateTimeOffset now)
    {
        if (this == Withings)
        {
            athlete.WithingsConnected(now);
        }
        else if (this == Garmin)
        {
            athlete.GarminConnected(now);
        }
        else
        {
            athlete.PolarConnected(now);
        }
    }

    public void Disconnected(Athlete athlete)
    {
        if (this == Withings)
        {
            athlete.WithingsDisconnected();
        }
        else if (this == Garmin)
        {
            athlete.GarminDisconnected();
        }
        else
        {
            athlete.PolarDisconnected();
        }
    }

    /// <summary>A watch has a page of its own in Profil, with its heart rate sensor (#904, ADR 0062 section 6); a scale has none.</summary>
    public bool IsWatch => this != Withings;

    /// <summary>The heart rate sensor the athlete chose for this watch; null leaves it to what the watch says.</summary>
    public string? SensorOf(Athlete athlete) => this == Garmin ? athlete.GarminSensor : athlete.PolarSensor;

    /// <summary>False, and nothing changes, when it is not a sensor.</summary>
    public bool ChooseSensor(Athlete athlete, string? sensor) => this == Garmin ? athlete.ChooseGarminSensor(sensor) : athlete.ChoosePolarSensor(sensor);

    /// <summary>
    /// What the athlete did not let this app send, from the permissions Open Wearables gives as its <c>scope</c>. Only
    /// Garmin lets them refuse activities or health data apart. Without a scope nothing is known, so nothing is said:
    /// Open Wearables keeps none both when it could not read the permissions and when none is left.
    /// </summary>
    public MissingAccess MissingFrom(string? scope)
    {
        if (this != Garmin || string.IsNullOrWhiteSpace(scope))
        {
            return MissingAccess.None;
        }

        var granted = scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (granted.Contains("ACTIVITY_EXPORT") ? MissingAccess.None : MissingAccess.Activities)
            | (granted.Contains("HEALTH_EXPORT") ? MissingAccess.None : MissingAccess.Health);
    }

    public string SettingsPath => $"/profile/{Key}";

    public string ConnectPath => $"/profile/{Key}/connect";

    public string DisconnectPath => $"/profile/{Key}/disconnect";

    public string ReturnPath => $"/profile/{Key}/return";
}
