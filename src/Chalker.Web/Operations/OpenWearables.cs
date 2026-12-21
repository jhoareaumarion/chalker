using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalker.Web.Operations;

/// <summary>The state of an athlete's Withings connection as Open Wearables gives it (ADR 0058).</summary>
/// <param name="Status"><c>active</c>, <c>revoked</c> or <c>expired</c>.</param>
/// <param name="LastSyncedAt">The last time Open Wearables read Withings; null before the first one.</param>
internal sealed record WithingsConnection(string Status, DateTimeOffset? LastSyncedAt)
{
    public bool Active => Status == "active";
}

/// <summary>What Open Wearables answered about a connection: the connection, none, or no answer.</summary>
internal sealed record ConnectionRead(bool Answered, WithingsConnection? Connection);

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

    /// <summary>Handing the code over: Open Wearables exchanges it with Withings meanwhile.</summary>
    public static readonly TimeSpan HandOverTimeout = TimeSpan.FromSeconds(25);

    /// <summary>Deletions call Withings first and can take over a minute.</summary>
    public static readonly TimeSpan DeleteTimeout = TimeSpan.FromSeconds(120);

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

    /// <summary>The consent page of Withings for this user, and the single-use state that comes back with its answer. Null on failure.</summary>
    public async Task<(Uri Url, string State)?> Authorize(Guid user, Uri returnUrl, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/oauth/withings/authorize?user_id={user}&redirect_uri={Uri.EscapeDataString(returnUrl.AbsoluteUri)}");
        var answer = await Send<Authorization>(request, "ask for the consent address", ShortTimeout, HttpStatusCode.OK, cancellationToken);
        if (answer is null || string.IsNullOrEmpty(answer.State)
            || !Uri.TryCreate(answer.AuthorizationUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        return (url, answer.State);
    }

    /// <summary>
    /// Hands the answer of Withings over to Open Wearables, without following its redirect. Only a 303 to the return
    /// address Chalker gave is a success; any other answer, or none, is a failure.
    /// </summary>
    public async Task<bool> HandOver(string code, string state, Uri returnUrl, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/oauth/withings/callback?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state)}");
        using var timeout = Timeout(HandOverTimeout, cancellationToken);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            var success = response.StatusCode == HttpStatusCode.SeeOther && response.Headers.Location?.OriginalString == returnUrl.AbsoluteUri;
            if (!success)
            {
                logger.LogWarning("Open Wearables did not connect Withings: it answered {Status}", (int)response.StatusCode);
            }

            return success;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Open Wearables did not connect Withings: {Reason}", e.GetType().Name);
            return false;
        }
    }

    /// <summary>The user's Withings connection, if any; <c>Answered</c> is false when Open Wearables did not answer in time.</summary>
    public async Task<ConnectionRead> Withings(Guid user, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"/api/v1/users/{user}/connections");
        var connections = await Send<List<Connection>>(request, "read the connections", ReadTimeout, HttpStatusCode.OK, cancellationToken);
        if (connections is null)
        {
            return new(false, null);
        }

        var withings = connections.FirstOrDefault(c => c.Provider == "withings");
        return new(true, withings is null ? null : new WithingsConnection(withings.Status ?? "", withings.LastSyncedAt));
    }

    /// <summary>Deletes the user's Withings data and tokens; the connection stays, revoked. True when done (a 404 counts as done).</summary>
    public Task<bool> DeleteWithingsData(Guid user, CancellationToken cancellationToken) =>
        Delete($"/api/v1/users/{user}/connections/withings/data", "delete the Withings data", cancellationToken);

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

    private sealed record CreatedUser(Guid Id);

    private sealed record Authorization([property: JsonPropertyName("authorization_url")] string? AuthorizationUrl, string? State);

    private sealed record Connection(string? Provider, string? Status, [property: JsonPropertyName("last_synced_at")] DateTimeOffset? LastSyncedAt);
}
