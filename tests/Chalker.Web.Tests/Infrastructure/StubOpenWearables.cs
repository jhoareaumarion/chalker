using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// Stands for Open Wearables 0.11.0 (ADR 0058), as its source answers the calls Chalker makes (the contract is in a
/// comment of #832). It keeps every request, refuses one without the key, and can be told to fail.
/// </summary>
public sealed class StubOpenWearables : HttpMessageHandler
{
    public const string Key = "stub-wearables-key-0123456789";
    public const string BaseUrl = "http://open-wearables.test:8000";
    public const string Consent = "https://account.withings.com/oauth2_user/authorize2?client_id=x&state=";
    public const string PolarConsent = "https://flow.polar.com/oauth2/authorization?response_type=code&client_id=x&scope=accesslink.read_all&state=";

    private readonly ConcurrentQueue<Sent> _requests = new();
    private int _states;

    public sealed record Sent(HttpMethod Method, string PathAndQuery, string? Body, string? Key);

    public IReadOnlyCollection<Sent> Requests => _requests;

    /// <summary>The users created, in order.</summary>
    public ConcurrentQueue<Guid> Users { get; } = new();

    /// <summary>The Withings connection of each user: status and last sync; absent means none.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> Connections { get; } = new();

    /// <summary>The Polar connection of each user (#862), as <see cref="Connections"/>.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> PolarConnections { get; } = new();

    private static readonly string[] Providers = ["withings", "polar"];

    private ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> Of(string provider) =>
        provider == "polar" ? PolarConnections : Connections;

    /// <summary>The weigh-in values of each user, one row per value, as the timeseries gives them.</summary>
    public ConcurrentDictionary<Guid, List<Sample>> Samples { get; } = new();

    /// <summary>The rows in a page of the timeseries; Open Wearables takes the limit asked, the tests make pages small.</summary>
    public int PageSize { get; set; } = 1000;

    /// <summary>One value of the timeseries: its instant in UTC, the offset of the scale ("+01:00" or null), its type and value.</summary>
    public sealed record Sample(DateTimeOffset Timestamp, string? ZoneOffset, string Type, double Value);

    /// <summary>Adds the values of a weigh-in: the weight, and the fat and muscle mass when given.</summary>
    public void WeighIn(Guid user, DateTimeOffset at, double weight, double? fat = null, double? muscle = null, string? zoneOffset = "+01:00")
    {
        var samples = Samples.GetOrAdd(user, _ => []);
        lock (samples)
        {
            samples.Add(new(at, zoneOffset, "weight", weight));
            if (fat is { } f)
            {
                samples.Add(new(at, zoneOffset, "body_fat_mass", f));
            }

            if (muscle is { } m)
            {
                samples.Add(new(at, zoneOffset, "skeletal_muscle_mass", m));
            }
        }
    }

    /// <summary>Every state given, the last one last.</summary>
    public ConcurrentQueue<string> States { get; } = new();

    /// <summary>Answers instead of the normal one, by the start of the path ("/api/v1/oauth/withings/callback", "DELETE /api/v1/users/"...).</summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> Faults { get; } = new();

    /// <summary>The address the callback redirects to on success; null redirects to the redirect_uri given at authorize.</summary>
    public string? RedirectUri { get; private set; }

    public void Clear() => _requests.Clear();

    public static HttpResponseMessage Throw() => throw new HttpRequestException("Connection refused");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var key = request.Headers.TryGetValues("X-Open-Wearables-API-Key", out var keys) ? keys.Single() : null;
        var path = request.RequestUri!.AbsolutePath;
        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        _requests.Enqueue(new(request.Method, request.RequestUri.PathAndQuery, body, key));

        foreach (var (prefix, fault) in Faults)
        {
            if ((request.Method + " " + path).StartsWith(prefix, StringComparison.Ordinal) || path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return fault();
            }
        }

        if (path is "/api/v1/oauth/withings/callback" or "/api/v1/oauth/polar/callback")
        {
            // No key is needed here: Withings calls it. A refusal or a state it does not know gives the error page or a 400.
            var known = States.Contains(query["state"] ?? "");
            return known && query["code"] is { Length: > 0 }
                ? Redirect(RedirectUri!)
                : Json(HttpStatusCode.BadRequest, new { detail = "Invalid or expired state" });
        }

        if (key != Key)
        {
            return Json(HttpStatusCode.Unauthorized, new { detail = "Invalid API key" });
        }

        if (request.Method == HttpMethod.Post && path == "/api/v1/users")
        {
            var id = Guid.NewGuid();
            Users.Enqueue(id);
            return Json(HttpStatusCode.Created, new { id, first_name = (string?)null, email = (string?)null });
        }

        if (request.Method == HttpMethod.Get && path is "/api/v1/oauth/withings/authorize" or "/api/v1/oauth/polar/authorize")
        {
            var state = $"stub-state-{Interlocked.Increment(ref _states)}-{Guid.NewGuid():N}";
            States.Enqueue(state);
            RedirectUri = query["redirect_uri"];
            return Json(HttpStatusCode.OK, new { authorization_url = (path.Contains("polar", StringComparison.Ordinal) ? PolarConsent : Consent) + state, state });
        }

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["api", "v1", "users", var user, "connections"] && request.Method == HttpMethod.Get)
        {
            var id = Guid.Parse(user);
            return Json(HttpStatusCode.OK, Providers
                .Where(provider => Of(provider).ContainsKey(id))
                .Select(provider => (provider, c: Of(provider)[id]))
                .Select(p => new { id = Guid.NewGuid(), user_id = id, p.provider, status = p.c.Status, last_synced_at = p.c.LastSyncedAt })
                .ToArray());
        }

        if (parts is ["api", "v1", "users", var reader, "timeseries"] && request.Method == HttpMethod.Get)
        {
            // As Open Wearables 0.11.0: start included, end excluded, the types and the provider asked, sorted by time,
            // then a page at a time with an opaque cursor. An unknown user answers 200 and empty.
            var (start, end) = (DateTimeOffset.Parse(query["start_time"]!, CultureInfo.InvariantCulture), DateTimeOffset.Parse(query["end_time"]!, CultureInfo.InvariantCulture));
            var types = query.GetValues("types") ?? [];
            List<Sample> all;
            var samples = Samples.GetValueOrDefault(Guid.Parse(reader)) ?? [];
            lock (samples)
            {
                all = [.. samples.Where(v => v.Timestamp >= start && v.Timestamp < end && types.Contains(v.Type) && query["provider"] == "withings").OrderBy(v => v.Timestamp)];
            }

            var from = query["cursor"] is { } cursor ? int.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(cursor)), CultureInfo.InvariantCulture) : 0;
            var page = all.Skip(from).Take(Math.Min(PageSize, int.Parse(query["limit"]!, CultureInfo.InvariantCulture))).ToList();
            var more = from + page.Count < all.Count;
            return Json(HttpStatusCode.OK, new
            {
                data = page.Select(v => new { timestamp = v.Timestamp.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), zone_offset = v.ZoneOffset, type = v.Type, value = v.Value, unit = "kg" }),
                pagination = new { next_cursor = more ? Convert.ToBase64String(Encoding.UTF8.GetBytes((from + page.Count).ToString(CultureInfo.InvariantCulture))) : null, previous_cursor = (string?)null, has_more = more, total_count = all.Count },
                metadata = new { resolution = "raw", sample_count = page.Count },
            });
        }

        if (parts is ["api", "v1", "users", var owner, "connections", "withings" or "polar", "data"] && request.Method == HttpMethod.Delete)
        {
            var id = Guid.Parse(owner);
            var connections = Of(parts[5]);
            if (!connections.TryGetValue(id, out var c))
            {
                return Json(HttpStatusCode.NotFound, new { detail = "Not found" });
            }

            connections[id] = ("revoked", c.LastSyncedAt);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (parts is ["api", "v1", "users", var deleted] && request.Method == HttpMethod.Delete)
        {
            Connections.TryRemove(Guid.Parse(deleted), out _);
            PolarConnections.TryRemove(Guid.Parse(deleted), out _);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return Json(HttpStatusCode.NotFound, new { detail = "Not Found" });
    }

    /// <summary>The callback of Open Wearables after it has saved the tokens.</summary>
    public static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.SeeOther);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object value) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
}
