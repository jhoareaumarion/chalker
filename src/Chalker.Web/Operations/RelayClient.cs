using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalker.Web.Operations;

/// <summary>What a brand gives for a code or a renewal token, as the phone receives it.</summary>
/// <param name="ExpiresIn">The life of the access token, in seconds.</param>
/// <param name="UserId">The brand's identifier of the user.</param>
/// <param name="Scope">What the athlete accepted; absent when the brand does not say.</param>
/// <param name="RenewalToken">Withings only.</param>
internal sealed record RelayTokens(
    string AccessToken,
    long ExpiresIn,
    string UserId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RenewalToken);

/// <summary>The tokens; or none, and then whether the brand is known to have refused the code.</summary>
internal sealed record RelayAnswer(RelayTokens? Tokens, bool Refused = false);

/// <summary>
/// The calls of the relay to the token address of a brand (ADR 0069): one request, never a second one, since a code used
/// twice makes Polar delete every token. Only the brand, the step, a reason written here and a status number are logged:
/// never what was sent, nor what was answered.
/// </summary>
internal sealed class RelayClient(HttpClient http, TimeProvider time, ILogger<RelayClient> logger)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>The answers hold a few hundred bytes.</summary>
    public const int MaxAnswerBytes = 64 * 1024;

    /// <summary>
    /// Withings' « The authorization code is absent or incorrect » (https://developer.withings.com/llms.md), its only
    /// documented status that can mean nothing but a refusal. None is known for a renewal token (ADR 0069): when one has
    /// been seen, it goes in <see cref="Renew"/>.
    /// </summary>
    private const int WithingsCodeRefused = 304;

    private const string ExchangeStep = "exchange";
    private const string RenewalStep = "renewal";

    public Task<RelayAnswer> Exchange(RelayApplication app, string code, CancellationToken cancellation)
    {
        KeyValuePair<string, string>[] fields =
        [
            new("grant_type", "authorization_code"),
            new("code", code),
            new("redirect_uri", app.ReturnUrl.AbsoluteUri),
        ];
        return app.Brand == RelayBrand.Polar
            ? ExchangeAtPolar(app, fields, cancellation)
            : AskWithings(app, ExchangeStep, fields, WithingsCodeRefused, cancellation);
    }

    public Task<RelayAnswer> Renew(RelayApplication withings, string renewalToken, CancellationToken cancellation) =>
        AskWithings(withings, RenewalStep, [new("grant_type", "refresh_token"), new("refresh_token", renewalToken)], refusal: null, cancellation);

    private async Task<RelayAnswer> ExchangeAtPolar(RelayApplication app, KeyValuePair<string, string>[] fields, CancellationToken cancellation)
    {
        var secret = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{app.ClientId}:{app.ClientSecret}")));
        if (await Send(app.Brand, ExchangeStep, fields, secret, cancellation) is not var (status, answer))
        {
            return new(null);
        }

        if (status == HttpStatusCode.OK)
        {
            return Read(app.Brand, ExchangeStep, answer, user: "x_user_id", renewable: false);
        }

        // An error is a 400 with its kind in the body.
        var error = Text(answer, "error");
        var refused = status == HttpStatusCode.BadRequest && error == "invalid_grant";
        var reason = refused ? "code refused" : error is "invalid_client" or "unauthorized_client" ? "our application refused" : "unexpected answer";
        return Failed(app.Brand, ExchangeStep, reason, (int)status, refused);
    }

    /// <summary>Withings answers 200 whatever happens, with a status of its own in the body.</summary>
    private async Task<RelayAnswer> AskWithings(RelayApplication app, string step, KeyValuePair<string, string>[] fields, int? refusal, CancellationToken cancellation)
    {
        fields = [new("action", "requesttoken"), new("client_id", app.ClientId), new("client_secret", app.ClientSecret), .. fields];
        if (await Send(app.Brand, step, fields, authorization: null, cancellation) is not var (http, answer))
        {
            return new(null);
        }

        if (http != HttpStatusCode.OK)
        {
            return Failed(app.Brand, step, "unexpected answer", (int)http);
        }

        if (!int.TryParse(Text(answer, "status"), NumberStyles.None, CultureInfo.InvariantCulture, out var status))
        {
            return Failed(app.Brand, step, "malformed answer", (int)http);
        }

        if (status != 0)
        {
            var refused = status == refusal;
            return Failed(app.Brand, step, refused ? "code refused" : "error of Withings", status, refused);
        }

        return Read(app.Brand, step, answer.TryGetProperty("body", out var body) ? body : default, user: "userid", renewable: true);
    }

    /// <summary>The status and the JSON of the answer (undefined when it is not JSON), or null when none came in time.</summary>
    private async Task<(HttpStatusCode Status, JsonElement Answer)?> Send(
        RelayBrand brand, string step, KeyValuePair<string, string>[] fields, AuthenticationHeaderValue? authorization, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, brand.TokenAddress) { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Accept.Add(new("application/json"));
        request.Headers.Authorization = authorization;
        using var late = new CancellationTokenSource(Timeout, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(late.Token, cancellation);
        try
        {
            using var response = await http.SendAsync(request, either.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(either.Token);
            try
            {
                return (response.StatusCode, JsonElement.Parse(bytes));
            }
            catch (JsonException)
            {
                // The message of the exception may quote the answer.
                return (response.StatusCode, default);
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            Failed(brand, step, late.IsCancellationRequested ? "no answer in time" : "no answer", 0);
            return null;
        }
    }

    private RelayAnswer Read(RelayBrand brand, string step, JsonElement answer, string user, bool renewable)
    {
        var access = Text(answer, "access_token");
        var renewal = renewable ? Text(answer, "refresh_token") : null;
        var id = Text(answer, user);
        if (!AppRelay.IsToken(access) || (renewable && !AppRelay.IsToken(renewal))
            || !long.TryParse(Text(answer, "expires_in"), NumberStyles.None, CultureInfo.InvariantCulture, out var expiresIn) || expiresIn == 0
            || id is not { Length: > 0 and <= 32 } || !id.All(char.IsAsciiDigit))
        {
            return Failed(brand, step, "malformed answer", StatusCodes.Status200OK);
        }

        return new(new(access!, expiresIn, id, Text(answer, "scope"), renewal));
    }

    /// <summary>A text, or a number as text: Withings documents its user as either.</summary>
    private static string? Text(JsonElement answer, string name)
    {
        if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty(name, out var value))
        {
            return null;
        }

        try
        {
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            };
        }
        catch (InvalidOperationException)
        {
            // An escape that is not a character.
            return null;
        }
    }

    private RelayAnswer Failed(RelayBrand brand, string step, string reason, int status, bool refused = false)
    {
        logger.LogWarning("{Brand} {Step} failed: {Reason} (status {Status})", brand.Name, step, reason, status);
        return new(null, refused);
    }
}
