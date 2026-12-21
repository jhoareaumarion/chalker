using System.Linq.Expressions;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>
/// An app connected through Open Wearables (ADR 0058, #862): Withings or Polar. The connection works the same for both:
/// one Open Wearables user per athlete, a consent page of the provider, a return through Chalker, and a column that
/// tells a lost access from a disconnection on purpose. Only Withings is read (#833); Polar is collected for M38.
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

    public static readonly IReadOnlyList<WearableApp> All = [Withings, Polar];

    /// <summary>The apps that record workouts, proposed to done sessions (#902, ADR 0061): another one is added here.</summary>
    public static readonly IReadOnlyList<WearableApp> Watches = [Polar];

    /// <summary>The route constraint of the connection pages: one of the keys.</summary>
    public const string RouteConstraint = "regex(^(withings|polar)$)";

    private readonly Func<Athlete, DateTimeOffset?> _connectedAt = ConnectedAt.Compile();

    public static WearableApp? Find(string? key) => All.FirstOrDefault(a => a.Key == key);

    public DateTimeOffset? ConnectedAtOf(Athlete athlete) => _connectedAt(athlete);

    public void Connected(Athlete athlete, DateTimeOffset now)
    {
        if (this == Withings)
        {
            athlete.WithingsConnected(now);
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
        else
        {
            athlete.PolarDisconnected();
        }
    }

    public string ConnectPath => $"/profile/{Key}/connect";

    public string DisconnectPath => $"/profile/{Key}/disconnect";

    public string ReturnPath => $"/profile/{Key}/return";
}
