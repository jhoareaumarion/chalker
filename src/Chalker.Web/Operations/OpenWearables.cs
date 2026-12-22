using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>The state of an athlete's connection to an app as Open Wearables gives it (ADR 0058).</summary>
/// <param name="Status"><c>active</c>, <c>revoked</c> or <c>expired</c>.</param>
/// <param name="LastSyncedAt">The last time Open Wearables read the app; null before the first one.</param>
/// <param name="Scope">The permissions the athlete gave, separated by spaces; null when Open Wearables knows none.</param>
internal sealed record AppConnection(string Status, DateTimeOffset? LastSyncedAt, string? Scope = null)
{
    public bool Active => Status == "active";
}

/// <summary>What Open Wearables answered about the connections: by provider, or no answer.</summary>
internal sealed record ConnectionsRead(bool Answered, IReadOnlyDictionary<string, AppConnection> Connections)
{
    public AppConnection? Of(WearableApp app) => Connections.GetValueOrDefault(app.Key);
}

/// <summary>
/// The calls Chalker makes to Open Wearables 0.11.0 (ADR 0058; the contract is in a comment of #832). The user's
/// identifier always comes from the signed-in athlete's row, never from a request. Nothing about a request is logged
/// but the call and its outcome: never the key, a user's identifier with a code, the code or the state.
/// </summary>
internal sealed class OpenWearables(HttpClient http, ChalkerSettings settings, ILogger<OpenWearables> logger)
{
    public const string KeyHeader = "X-Open-Wearables-API-Key";

    /// <summary>Profil waits this long at most: it opens without the state rather than late.</summary>
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Creating a user and asking for the consent address.</summary>
    public static readonly TimeSpan ShortTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Handing the code over: Open Wearables exchanges it with the provider meanwhile.</summary>
    public static readonly TimeSpan HandOverTimeout = TimeSpan.FromSeconds(25);

    /// <summary>Deletions call the providers first and can take over a minute.</summary>
    public static readonly TimeSpan DeleteTimeout = TimeSpan.FromSeconds(120);

    /// <summary>One page of weigh-ins, read in the background.</summary>
    public static readonly TimeSpan SyncTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The most Open Wearables gives in a page.</summary>
    private const int PageSize = 1000;

    /// <summary>
    /// Years of daily weigh-ins, three values each, fit in a few dozen pages (#889): more means a cursor that does not move.
    /// </summary>
    private const int MaxPages = 50;

    /// <summary>The most days Open Wearables fetches at once from a provider: about ten years (#889, ADR 0059).</summary>
    public const int HistoryDays = 3650;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private WearablesSettings Options => settings.Wearables!;

    /// <summary>Creates a user without name or email. Not idempotent: the caller keeps the identifier at once. Null on failure.</summary>
    public async Task<Guid?> CreateUser(CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Post, "/api/v1/users");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        var answer = await Send<CreatedUser>(request, "create a user", ShortTimeout, HttpStatusCode.Created, cancellationToken);
        return answer?.Id;
    }

    /// <summary>The consent page of the app for this user, and the single-use state that comes back with its answer. Null on failure.</summary>
    public async Task<(Uri Url, string State)?> Authorize(WearableApp app, Guid user, Uri returnUrl, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/oauth/{app.Key}/authorize?user_id={user}&redirect_uri={Uri.EscapeDataString(returnUrl.AbsoluteUri)}");
        var answer = await Send<Authorization>(request, "ask for the consent address", ShortTimeout, HttpStatusCode.OK, cancellationToken);
        if (answer is null || string.IsNullOrEmpty(answer.State)
            || !Uri.TryCreate(answer.AuthorizationUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        return (url, answer.State);
    }

    /// <summary>
    /// Hands the answer of the app over to Open Wearables, without following its redirect. Only a 303 to the return
    /// address Chalker gave is a success; any other answer, or none, is a failure.
    /// </summary>
    public async Task<bool> HandOver(WearableApp app, string code, string state, Uri returnUrl, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/oauth/{app.Key}/callback?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state)}");
        using var timeout = Timeout(HandOverTimeout, cancellationToken);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            var success = response.StatusCode == HttpStatusCode.SeeOther && response.Headers.Location?.OriginalString == returnUrl.AbsoluteUri;
            if (!success)
            {
                logger.LogWarning("Open Wearables did not connect {App}: it answered {Status}", app.Name, (int)response.StatusCode);
            }

            return success;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Open Wearables did not connect {App}: {Reason}", app.Name, e.GetType().Name);
            return false;
        }
    }

    /// <summary>The user's connections, by provider, in one call; <c>Answered</c> is false when Open Wearables did not answer in time.</summary>
    public async Task<ConnectionsRead> Connections(Guid user, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/users/{user}/connections");
        var connections = await Send<List<Connection>>(request, "read the connections", ReadTimeout, HttpStatusCode.OK, cancellationToken);
        if (connections is null)
        {
            return new(false, new Dictionary<string, AppConnection>());
        }

        return new(true, connections
            .Where(c => c.Provider is not null)
            .GroupBy(c => c.Provider!)
            .ToDictionary(g => g.Key, g => new AppConnection(g.First().Status ?? "", g.First().LastSyncedAt, g.First().Scope)));
    }

    /// <summary>
    /// The values of the user's weigh-ins from <paramref name="from"/> to <paramref name="to"/> (excluded): weight, fat
    /// mass and muscle mass, one value per row, every page. Each instant takes the offset of the scale, or of
    /// <paramref name="zone"/> when there is none. Null when Open Wearables did not answer, or answered wrong.
    /// </summary>
    public async Task<IReadOnlyList<ReceivedValue>?> WeighIns(Guid user, DateTimeOffset from, DateTimeOffset to, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var values = new List<ReceivedValue>();
        string? cursor = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var query = $"/api/v1/users/{user}/timeseries?start_time={Instant(from)}&end_time={Instant(to)}"
                + $"&types={ReceivedValue.Weight}&types={ReceivedValue.FatMass}&types={ReceivedValue.MuscleMass}&provider=withings&limit={PageSize}"
                + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            using var request = Request(HttpMethod.Get, query);
            var answer = await Send<TimeSeries>(request, "read the weigh-ins", SyncTimeout, HttpStatusCode.OK, cancellationToken);
            if (answer?.Data is null || answer.Pagination is null)
            {
                return null;
            }

            foreach (var sample in answer.Data)
            {
                if (sample.Type is { } type && sample.Value is { } value && sample.Timestamp is { } at)
                {
                    values.Add(new(at.ToOffset(Offset(sample.ZoneOffset) ?? zone.GetUtcOffset(at)), type, value));
                }
            }

            if (!answer.Pagination.HasMore)
            {
                return values;
            }

            cursor = answer.Pagination.NextCursor;
            if (string.IsNullOrEmpty(cursor))
            {
                logger.LogWarning("Open Wearables did not read the weigh-ins: it gave more without a cursor");
                return null;
            }
        }

        logger.LogWarning("Open Wearables did not read the weigh-ins: more than {Pages} pages", MaxPages);
        return null;
    }

    /// <summary>
    /// Asks Open Wearables to fetch from the app the user's data of the last <see cref="HistoryDays"/> days (#889). It
    /// answers at once and fetches in the background: <see cref="HistoryRuns"/> tells when it is done. False on failure.
    /// </summary>
    public async Task<bool> AskHistory(WearableApp app, Guid user, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Post, $"/api/v1/providers/{app.Key}/users/{user}/sync/historical?days={HistoryDays}");
        return await Send<JsonObject>(request, $"ask for the {app.Name} history", ShortTimeout, HttpStatusCode.OK, cancellationToken) is not null;
    }

    /// <summary>
    /// The fetches of history from the app that Open Wearables started since <paramref name="since"/>, newest first, as
    /// it stores them: their status (<c>in_progress</c>, <c>success</c>, <c>partial</c>, <c>failed</c>...). Null on failure.
    /// </summary>
    public async Task<IReadOnlyList<HistoryRun>?> HistoryRuns(WearableApp app, Guid user, DateTimeOffset since, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/users/{user}/sync/history?scope=historical&provider={app.Key}&since={Instant(since)}&limit=20");
        return await Send<List<HistoryRun>>(request, $"read the {app.Name} history runs", ShortTimeout, HttpStatusCode.OK, cancellationToken);
    }

    /// <summary>
    /// Polar's workouts of the user, through the pass-through of Open Wearables: the last 30 days that Polar gives, as
    /// Polar gives them, without samples, zones or route (#877). Null when Open Wearables did not answer, or answered wrong.
    /// </summary>
    public async Task<IReadOnlyList<JsonObject>?> PolarWorkouts(Guid user, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/providers/polar/users/{user}/workouts?samples=false&zones=false&route=false");
        var answer = await Send<JsonArray>(request, "read the Polar workouts", SyncTimeout, HttpStatusCode.OK, cancellationToken);
        return answer?.OfType<JsonObject>().ToList();
    }

    /// <summary>One Polar workout with its samples and zones, never its route (#877). Null on failure.</summary>
    public async Task<JsonObject?> PolarWorkout(Guid user, string id, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/providers/polar/users/{user}/workouts/{Uri.EscapeDataString(id)}?samples=true&zones=true&route=false");
        return await Send<JsonObject>(request, "read a Polar workout", SyncTimeout, HttpStatusCode.OK, cancellationToken);
    }

    /// <summary>The user's workouts from one provider, in Open Wearables' common model with their zones, every page (#982). Null on failure.</summary>
    public Task<IReadOnlyList<JsonObject>?> Workouts(Guid user, string provider, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        Pages($"/api/v1/users/{user}/events/workouts?start_date={Instant(from)}&end_date={Instant(to)}&provider={provider}&include=zones", "read the workouts", cancellationToken);

    /// <summary>The user's nights, naps included, from one provider, in Open Wearables' common model, every page. Null on failure.</summary>
    public Task<IReadOnlyList<JsonObject>?> Sleeps(Guid user, string provider, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        Pages($"/api/v1/users/{user}/events/sleep?start_date={Instant(from)}&end_date={Instant(to)}&provider={provider}", "read the nights", cancellationToken);

    /// <summary>The raw values of these types from one provider, from <paramref name="from"/> to <paramref name="to"/>, every page. Null on failure.</summary>
    public Task<IReadOnlyList<JsonObject>?> Series(Guid user, string provider, DateTimeOffset from, DateTimeOffset to, IEnumerable<string> types, CancellationToken cancellationToken) =>
        Pages($"/api/v1/users/{user}/timeseries?start_time={Instant(from)}&end_time={Instant(to)}{string.Concat(types.Select(t => "&types=" + t))}&provider={provider}", "read the series", cancellationToken);

    /// <summary>
    /// The user's recovery scores from one provider recorded from <paramref name="from"/> to <paramref name="to"/>, every
    /// page (#955): for Polar, its Nightly Recharge, one a night, with the night's RMSSD and heart rate in its
    /// <c>components</c>. These pages go by <c>offset</c>, not by cursor. Null on failure.
    /// </summary>
    public async Task<IReadOnlyList<JsonObject>?> RecoveryScores(Guid user, string provider, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var rows = new List<JsonObject>();
        for (var page = 0; page < MaxPages; page++)
        {
            using var request = Request(HttpMethod.Get, $"/api/v1/users/{user}/health-scores?category=recovery&provider={provider}&start_date={Instant(from)}&end_date={Instant(to)}&limit={PageSize}&offset={rows.Count}");
            var answer = await Send<RawPage>(request, "read the recovery scores", SyncTimeout, HttpStatusCode.OK, cancellationToken);
            if (answer?.Data is null || answer.Pagination is null)
            {
                return null;
            }

            rows.AddRange(answer.Data.OfType<JsonObject>());
            if (!answer.Pagination.HasMore)
            {
                return rows;
            }

            if (answer.Data.Count == 0)
            {
                logger.LogWarning("Open Wearables did not read the recovery scores: it gave more with an empty page");
                return null;
            }
        }

        logger.LogWarning("Open Wearables did not read the recovery scores: more than {Pages} pages", MaxPages);
        return null;
    }

    /// <summary>Every page of a paginated answer, as received. Null when one page fails, or when the cursor does not move.</summary>
    private async Task<IReadOnlyList<JsonObject>?> Pages(string query, string what, CancellationToken cancellationToken)
    {
        var rows = new List<JsonObject>();
        string? cursor = null;
        for (var page = 0; page < MaxPages; page++)
        {
            using var request = Request(HttpMethod.Get, $"{query}&limit={PageSize}" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"));
            var answer = await Send<RawPage>(request, what, SyncTimeout, HttpStatusCode.OK, cancellationToken);
            if (answer?.Data is null || answer.Pagination is null)
            {
                return null;
            }

            rows.AddRange(answer.Data.OfType<JsonObject>());
            if (!answer.Pagination.HasMore)
            {
                return rows;
            }

            cursor = answer.Pagination.NextCursor;
            if (string.IsNullOrEmpty(cursor))
            {
                logger.LogWarning("Open Wearables did not {What}: it gave more without a cursor", what);
                return null;
            }
        }

        logger.LogWarning("Open Wearables did not {What}: more than {Pages} pages", what, MaxPages);
        return null;
    }

    /// <summary>Deletes the user's data and tokens of the app; the connection stays, revoked. True when done (a 404 counts as done).</summary>
    public Task<bool> DeleteData(WearableApp app, Guid user, CancellationToken cancellationToken) =>
        Delete($"/api/v1/users/{user}/connections/{app.Key}/data", $"delete the {app.Name} data", cancellationToken);

    /// <summary>Deletes the user with all its connections and data. True when done (a 404 counts as done).</summary>
    public Task<bool> DeleteUser(Guid user, CancellationToken cancellationToken) =>
        Delete($"/api/v1/users/{user}", "delete a user", cancellationToken);

    private async Task<bool> Delete(string path, string what, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Delete, path);
        using var timeout = Timeout(DeleteTimeout, cancellationToken);
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
            {
                return true;
            }

            logger.LogWarning("Open Wearables did not {What}: it answered {Status}", what, (int)response.StatusCode);
            return false;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Open Wearables did not {What}: {Reason}", what, e.GetType().Name);
            return false;
        }
    }

    private async Task<T?> Send<T>(HttpRequestMessage request, string what, TimeSpan limit, HttpStatusCode expected, CancellationToken cancellationToken)
        where T : class
    {
        using var timeout = Timeout(limit, cancellationToken);
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            if (response.StatusCode != expected)
            {
                logger.LogWarning("Open Wearables did not {What}: it answered {Status}", what, (int)response.StatusCode);
                return null;
            }

            return JsonSerializer.Deserialize<T>(await response.Content.ReadAsStringAsync(timeout.Token), Json);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Open Wearables did not {What}: {Reason}", what, e.GetType().Name);
            return null;
        }
    }

    private HttpRequestMessage Request(HttpMethod method, string pathAndQuery)
    {
        var request = new HttpRequestMessage(method, new Uri(Options.BaseUrl.AbsoluteUri.TrimEnd('/') + pathAndQuery));
        request.Headers.Add(KeyHeader, Options.ApiKey);
        return request;
    }

    private static CancellationTokenSource Timeout(TimeSpan limit, CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(limit);
        return source;
    }

    private static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The offset of the scale, as <c>+01:00</c> or <c>-05:30</c>; null when absent or not one.</summary>
    private static TimeSpan? Offset(string? zone) =>
        zone is { Length: 6 } && (zone[0] is '+' or '-')
        && TimeSpan.TryParseExact(zone[1..], @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture, out var offset) && offset <= TimeSpan.FromHours(14)
            ? (zone[0] == '-' ? -offset : offset)
            : null;

    /// <summary>A fetch of history as Open Wearables stores it; <c>EndedAt</c> is null while it runs.</summary>
    internal sealed record HistoryRun(string? Status, [property: JsonPropertyName("ended_at")] DateTimeOffset? EndedAt)
    {
        /// <summary>Done, and the weigh-ins are there: a partial one fetched some of the types.</summary>
        public bool Done => Status is "success" or "partial" && EndedAt is not null;

        /// <summary>Ended without the weigh-ins: asked again.</summary>
        public bool Failed => Status is "failed" or "cancelled" or "stale" or "unfinished" or "skipped";
    }

    private sealed record CreatedUser(Guid Id);

    private sealed record TimeSeries(List<Sample>? Data, Pagination? Pagination);

    private sealed record RawPage(JsonArray? Data, Pagination? Pagination);

    private sealed record Sample(DateTimeOffset? Timestamp, [property: JsonPropertyName("zone_offset")] string? ZoneOffset, string? Type, double? Value);

    private sealed record Pagination([property: JsonPropertyName("next_cursor")] string? NextCursor, [property: JsonPropertyName("has_more")] bool HasMore);

    private sealed record Authorization([property: JsonPropertyName("authorization_url")] string? AuthorizationUrl, string? State);

    private sealed record Connection(string? Provider, string? Status, string? Scope, [property: JsonPropertyName("last_synced_at")] DateTimeOffset? LastSyncedAt);
}
