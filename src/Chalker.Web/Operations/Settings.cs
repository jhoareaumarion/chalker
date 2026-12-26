using System.Buffers.Text;
using System.Globalization;
using System.Net;
using Npgsql;

namespace Chalker.Web.Operations;

/// <summary>A required setting is missing or malformed. The message names the environment variable.</summary>
internal sealed class SettingsException(string message) : Exception(message);

internal sealed record AuthSettings(
    Uri Authority,
    string ClientId,
    string ClientSecret,
    string GroupClaim,
    string RequiredGroup,
    TimeSpan SessionLifetime);

internal sealed record DatabaseSettings(string ConnectionString)
{
    public static DatabaseSettings Load(IConfiguration config)
    {
        var reader = new SettingsReader(config);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = reader.Required("Chalker:Database:Host"),
            Port = reader.Int("Chalker:Database:Port", 5432),
            Database = reader.Required("Chalker:Database:Name"),
            Username = reader.Required("Chalker:Database:Username"),
            Password = reader.Required("Chalker:Database:Password"),
            Timeout = 5,
        };
        reader.ThrowIfInvalid();
        return new DatabaseSettings(builder.ConnectionString);
    }
}

/// <summary>Where bug reports become GitHub issues (#180). Without a token there is no report page.</summary>
internal sealed record BugReportSettings(string Token, string Repository);

/// <summary>The VAPID key pair of Web Push, in base64url (ADR 0027). Without it there are no notifications.</summary>
internal sealed record PushSettings(string PublicKey, string PrivateKey);

/// <summary>
/// Where a photo of the whiteboard is read (ADR 0041): an OpenAI-compatible service, its key and its model. Without
/// the address and the key there is no photo import.
/// </summary>
internal sealed record PhotoReadingSettings(Uri BaseUrl, string ApiKey, string Model, int MaxImageBytes, int TimeoutSeconds, int ReadsPerHour, int MaxImageSide = 1600, string? ReasoningEffort = "low");

/// <summary>
/// Where the connected apps are read, through Open Wearables (ADR 0058): its in-cluster address and its API key. Without
/// both nothing mentions an app. The key opens every user's data: it is never logged nor sent to the browser.
/// </summary>
/// <param name="Garmin">Whether Garmin is offered (ADR 0062 section 7). Off, its tile says « Bientôt » and its addresses answer 404.</param>
internal sealed record WearablesSettings(Uri BaseUrl, string ApiKey, bool Garmin = false)
{
    /// <summary>The apps an athlete can connect.</summary>
    public IReadOnlyList<WearableApp> Apps { get; } = [.. WearableApp.All.Where(a => a != WearableApp.Garmin || Garmin)];

    /// <summary>The app of this key, among those offered.</summary>
    public WearableApp? Find(string? key) => Apps.FirstOrDefault(a => a.Key == key);
}

/// <summary>
/// What the app calls under <c>/api</c> (#1149): the audience its access tokens must carry. Without it every address there
/// answers 404.
/// </summary>
internal sealed record ApiSettings(string Audience);

/// <summary>
/// Where the encrypted backups of the app are kept (#1092), and the most one backup and one athlete's backups may take.
/// Without the path their addresses answer 404.
/// </summary>
internal sealed record BackupSettings(string Path, int MaxBytes, int MaxAthleteBytes);

/// <summary>
/// The applications the phone signs in to Polar and Withings with (#1126, ADR 0069), apart from those of Open Wearables.
/// A brand without its application answers 404.
/// </summary>
/// <param name="ReturnScheme">The scheme of the app that the return page opens.</param>
internal sealed record RelaySettings(string ReturnScheme, RelayApplication? Polar, RelayApplication? Withings)
{
    /// <summary>The app published, then « Chalker test », for a trial on a workstation.</summary>
    public static readonly IReadOnlyList<string> Schemes = ["eu.hoareaumarion.chalker", "eu.hoareaumarion.chalker.test"];

    public RelayApplication? Find(string brand) => brand switch
    {
        "polar" => Polar,
        "withings" => Withings,
        _ => null,
    };
}

/// <summary>Every setting the web server needs, read once at startup. See docs/reference/configuration.md.</summary>
internal sealed record ChalkerSettings(
    Uri PublicUrl,
    AuthSettings Auth,
    DatabaseSettings Database,
    TimeZoneInfo TimeZone,
    IReadOnlyList<IPNetwork> TrustedProxies,
    int RequestsPerSecond,
    bool WarmupEnabled = true,
    BugReportSettings? BugReport = null,
    PushSettings? Push = null,
    PhotoReadingSettings? PhotoReading = null,
    WearablesSettings? Wearables = null,
    ApiSettings? Api = null,
    BackupSettings? Backups = null,
    RelaySettings? Relay = null,
    Uri? AndroidAppUrl = null)
{
    public static ChalkerSettings Load(IConfiguration config)
    {
        var reader = new SettingsReader(config);
        var publicUrl = reader.AbsoluteUrl("Chalker:PublicUrl");
        var auth = new AuthSettings(
            reader.AbsoluteUrl("Chalker:Auth:Authority")!,
            reader.Required("Chalker:Auth:ClientId"),
            reader.Required("Chalker:Auth:ClientSecret"),
            reader.Optional("Chalker:Auth:GroupClaim", "groups"),
            reader.Optional("Chalker:Auth:RequiredGroup", "chalker"),
            reader.TimeSpan("Chalker:Auth:SessionLifetime", System.TimeSpan.FromHours(24)));
        var timeZone = reader.TimeZone("Chalker:TimeZone", "Europe/Paris");
        var proxies = reader.Networks("Chalker:TrustedProxies");
        var requestsPerSecond = reader.Int("Chalker:RateLimit:RequestsPerSecond", 20);
        var warmup = reader.Bool("Chalker:Features:Warmup", true);

        var token = reader.Optional("Chalker:BugReport:Token", "");
        var repository = reader.Repository("Chalker:BugReport:Repository", "jhoareaumarion/chalker-feedbacks");
        var bugReport = token.Length == 0 ? null : new BugReportSettings(token, repository);

        var push = reader.KeyPair("Chalker:Push:PublicKey", "Chalker:Push:PrivateKey");
        var photoReading = reader.PhotoReading();
        var wearables = reader.Wearables();
        var api = reader.Api(auth.ClientId);
        var backups = reader.Backups();
        var relay = reader.Relay(publicUrl);

        // Where to get the Android app (#1139). Empty: the site never speaks of it.
        var androidApp = reader.Optional("Chalker:AndroidApp:Url", "").Length == 0 ? null : reader.AbsoluteUrl("Chalker:AndroidApp:Url");

        DatabaseSettings? database = null;
        try
        {
            database = DatabaseSettings.Load(config);
        }
        catch (SettingsException e)
        {
            reader.Add(e.Message);
        }

        reader.ThrowIfInvalid();
        return new ChalkerSettings(publicUrl!, auth, database!, timeZone!, proxies, requestsPerSecond, warmup, bugReport, push, photoReading, wearables, api, backups, relay, androidApp);
    }
}

/// <summary>Reads settings and collects every problem, so one start reports them all.</summary>
internal sealed class SettingsReader(IConfiguration config)
{
    private readonly List<string> _problems = [];

    public void Add(string problem) => _problems.Add(problem);

    public void ThrowIfInvalid()
    {
        if (_problems.Count > 0)
        {
            throw new SettingsException(string.Join(Environment.NewLine, _problems));
        }
    }

    public string Required(string key)
    {
        var value = config[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            _problems.Add($"{EnvName(key)} is required.");
            return "";
        }

        return value.Trim();
    }

    public string Optional(string key, string fallback)
    {
        var value = config[key];
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    /// <summary>The photo-reading group (ADR 0041): the address and the key together, or neither: the feature is off.</summary>
    /// <param name="ignoreEnabled">The <c>read-photo</c> command sets it: the flag turns the feature off in the app, not the operator's tool.</param>
    public PhotoReadingSettings? PhotoReading(bool ignoreEnabled = false)
    {
        var enabled = Bool("Chalker:PhotoReading:Enabled", true);
        var url = Optional("Chalker:PhotoReading:BaseUrl", "");
        var key = Optional("Chalker:PhotoReading:ApiKey", "");
        var model = Optional("Chalker:PhotoReading:Model", "gemini-flash");
        var maxBytes = Int("Chalker:PhotoReading:MaxImageBytes", 10 * 1024 * 1024);
        var timeout = Int("Chalker:PhotoReading:TimeoutSeconds", 60);
        var perHour = Int("Chalker:PhotoReading:ReadsPerHour", 10);
        var side = Int("Chalker:PhotoReading:MaxImageSide", 1600);
        var effort = Optional("Chalker:PhotoReading:ReasoningEffort", "low");
        if (url.Length == 0 && key.Length == 0)
        {
            return null;
        }

        if (url.Length == 0 || key.Length == 0)
        {
            Add("Chalker__PhotoReading__BaseUrl and Chalker__PhotoReading__ApiKey must both be set, or neither.");
            return null;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var baseUrl) || baseUrl.Scheme is not ("http" or "https"))
        {
            Add("Chalker__PhotoReading__BaseUrl must be an absolute http or https URL.");
            return null;
        }

        if (!enabled && !ignoreEnabled)
        {
            return null;
        }

        return new PhotoReadingSettings(baseUrl, key, model, maxBytes, timeout, perHour, side, effort.Equals("off", StringComparison.OrdinalIgnoreCase) ? null : effort);
    }

    /// <summary>Open Wearables (ADR 0058): the address and the key together, or neither: no app is offered.</summary>
    public WearablesSettings? Wearables()
    {
        var url = Optional("Chalker:Wearables:BaseUrl", "");
        var key = Optional("Chalker:Wearables:ApiKey", "");
        if (url.Length == 0 && key.Length == 0)
        {
            return null;
        }

        if (url.Length == 0 || key.Length == 0)
        {
            Add("Chalker__Wearables__BaseUrl and Chalker__Wearables__ApiKey must both be set, or neither.");
            return null;
        }

        if (!Uri.TryCreate(url.TrimEnd('/'), UriKind.Absolute, out var baseUrl) || baseUrl.Scheme is not ("http" or "https"))
        {
            Add("Chalker__Wearables__BaseUrl must be an absolute http or https URL.");
            return null;
        }

        return new WearablesSettings(baseUrl, key, Bool("Chalker:Wearables:GarminEnabled", false));
    }

    /// <summary>The audience of the app's tokens. Never the site's client: its ID tokens carry that one and would be accepted.</summary>
    public ApiSettings? Api(string siteClientId)
    {
        var audience = Optional("Chalker:Api:Audience", "");
        if (audience.Length == 0)
        {
            return null;
        }

        if (audience == siteClientId)
        {
            Add("Chalker__Api__Audience must differ from Chalker__Auth__ClientId.");
        }

        return new ApiSettings(audience);
    }

    /// <summary>The defaults let the ten backups that the rotation keeps at most all be of the largest size.</summary>
    public BackupSettings? Backups()
    {
        var path = Optional("Chalker:Backups:Path", "");
        var maxBytes = Int("Chalker:Backups:MaxBytes", 100 * 1024 * 1024);
        var maxAthleteBytes = Int("Chalker:Backups:MaxAthleteBytes", 1000 * 1024 * 1024);
        if (path.Length == 0)
        {
            return null;
        }

        if (!Path.IsPathFullyQualified(path))
        {
            Add("Chalker__Backups__Path must be an absolute path.");
        }

        return new BackupSettings(path, maxBytes, maxAthleteBytes);
    }

    /// <summary>The relay (ADR 0069): for each brand the identifier and the secret together, or neither.</summary>
    public RelaySettings? Relay(Uri? publicUrl)
    {
        var scheme = Optional("Chalker:Apps:ReturnScheme", RelaySettings.Schemes[0]);
        if (!RelaySettings.Schemes.Contains(scheme))
        {
            Add($"Chalker__Apps__ReturnScheme must be {string.Join(" or ", RelaySettings.Schemes)}.");
        }

        var polar = Application(RelayBrand.Polar, publicUrl);
        var withings = Application(RelayBrand.Withings, publicUrl);
        return polar is null && withings is null ? null : new RelaySettings(scheme, polar, withings);
    }

    private RelayApplication? Application(RelayBrand brand, Uri? publicUrl)
    {
        var id = Optional($"Chalker:Apps:{brand.Name}:ClientId", "");
        var secret = Optional($"Chalker:Apps:{brand.Name}:ClientSecret", "");
        if (id.Length == 0 && secret.Length == 0)
        {
            return null;
        }

        if (id.Length == 0 || secret.Length == 0)
        {
            Add($"Chalker__Apps__{brand.Name}__ClientId and Chalker__Apps__{brand.Name}__ClientSecret must both be set, or neither.");
            return null;
        }

        // Without a public address the start stops anyway, for that reason.
        return publicUrl is null ? null : new RelayApplication(brand, id, secret, new Uri(publicUrl, $"/api/v1/apps/{brand.Key}/return"));
    }

    public Uri? AbsoluteUrl(string key)
    {
        var value = Required(key);
        if (value.Length == 0)
        {
            return null;
        }

        if (Uri.TryCreate(value.TrimEnd('/'), UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http"))
        {
            return uri;
        }

        _problems.Add($"{EnvName(key)} must be an absolute http or https URL.");
        return null;
    }

    public string Repository(string key, string fallback)
    {
        var value = Optional(key, fallback);
        var parts = value.Split('/');
        if (parts.Length != 2 || parts.Any(p => p.Length == 0 || p is "." or ".." || !p.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
        {
            _problems.Add($"{EnvName(key)} must be a GitHub repository as owner/name.");
        }

        return value;
    }

    /// <summary>Both keys or neither: an uncompressed P-256 point and its 32-byte private value.</summary>
    public PushSettings? KeyPair(string publicName, string privateName)
    {
        var publicKey = Optional(publicName, "");
        var privateKey = Optional(privateName, "");
        if (publicKey.Length == 0 && privateKey.Length == 0)
        {
            return null;
        }

        if (!IsBase64Url(publicKey, 65) || Base64Url.DecodeFromChars(publicKey)[0] != 4)
        {
            _problems.Add($"{EnvName(publicName)} must be the base64url public key of a VAPID pair (65 bytes).");
        }

        if (!IsBase64Url(privateKey, 32))
        {
            _problems.Add($"{EnvName(privateName)} must be the base64url private key of a VAPID pair (32 bytes).");
        }

        return new PushSettings(publicKey, privateKey);
    }

    private static bool IsBase64Url(string value, int bytes) =>
        Base64Url.IsValid(value, out var length) && length == bytes;

    public bool Bool(string key, bool fallback)
    {
        var value = config[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        if (bool.TryParse(value.Trim(), out var result))
        {
            return result;
        }

        _problems.Add($"{EnvName(key)} must be true or false.");
        return fallback;
    }

    public int Int(string key, int fallback)
    {
        var value = config[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result > 0)
        {
            return result;
        }

        _problems.Add($"{EnvName(key)} must be a positive whole number.");
        return fallback;
    }

    public TimeSpan TimeSpan(string key, TimeSpan fallback)
    {
        var value = config[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        if (System.TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var result) && result > System.TimeSpan.Zero)
        {
            return result;
        }

        _problems.Add($"{EnvName(key)} must be a positive duration such as 24:00:00.");
        return fallback;
    }

    public TimeZoneInfo? TimeZone(string key, string fallback)
    {
        var id = Optional(key, fallback);
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
        {
            return zone;
        }

        _problems.Add($"{EnvName(key)} must be an IANA time zone such as Europe/Paris.");
        return null;
    }

    public IReadOnlyList<IPNetwork> Networks(string key)
    {
        var networks = new List<IPNetwork>();
        foreach (var part in Optional(key, "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPNetwork.TryParse(part, out var network))
            {
                networks.Add(network);
            }
            else
            {
                _problems.Add($"{EnvName(key)} must be a comma-separated list of CIDR ranges.");
            }
        }

        return networks;
    }

    private static string EnvName(string key) => key.Replace(":", "__", StringComparison.Ordinal);
}
