using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Chalker.Web.Auth;
using Chalker.Web.Resources;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Primitives;

namespace Chalker.Web.Operations;

/// <summary>
/// The relay (#1126, ADR 0069): the phone signs in to Polar and Withings with its own tokens, and the server only adds the
/// secret of our application. Nothing is stored: a sign-in under way is in memory, a code or a token only passes.
/// </summary>
internal static class AppRelay
{
    public const int MaxBodyBytes = 8 * 1024;
    public const int SignInsPerHour = 10;
    public const int RenewalsPerHour = 30;

    private const int MaxStateLength = 128;
    private const int MaxCodeLength = 512;
    private const int MaxSealedLength = 4096;

    public static void AddAppRelay(this IServiceCollection services)
    {
        services.AddSingleton<RelaySignIns>();
        services.AddSingleton<RelayCodes>();
        services.AddSingleton<RelayLimits>();
        // No request line is logged, no redirect followed, and no trace identifier sent. A connection serves once: on one
        // that the brand has closed meanwhile, .NET may send a request again by itself.
        services.AddHttpClient<RelayClient>()
            .ConfigureHttpClient(c =>
            {
                c.Timeout = Timeout.InfiniteTimeSpan;
                c.MaxResponseContentBufferSize = RelayClient.MaxAnswerBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                PooledConnectionLifetime = TimeSpan.Zero,
                ActivityHeadersPropagator = null,
            })
            .RemoveAllLoggers();
    }

    /// <summary>The addresses that need the token of the app.</summary>
    public static void MapRelay(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/v1/apps/{brand}/sign-in", SignIn);
        routes.MapPost("/v1/apps/{brand}/token", Exchange);
        routes.MapPost("/v1/apps/withings/renewal", Renew);
    }

    /// <summary>Where the brand sends the browser, which has no token.</summary>
    public static void MapRelayReturn(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/apps/{brand}/return", Return).AllowAnonymous();
        // A brand checks with HEAD that the address answers: it uses up nothing.
        routes.MapMethods("/api/v1/apps/{brand}/return", [HttpMethods.Head], (string brand, ChalkerSettings settings) =>
            settings.Relay?.Find(brand) is null ? NotFound() : Results.Ok()).AllowAnonymous();
    }

    /// <summary>What RFC 6749 allows in a code or a token, and nothing longer than <paramref name="max"/>.</summary>
    private static bool IsVisibleAscii(string? value, int max) =>
        value is { Length: > 0 } && value.Length <= max && value.All(c => c is >= '!' and <= '~');

    public static bool IsToken(string? value) => IsVisibleAscii(value, 4096);

    private static async Task<IResult> SignIn(string brand, HttpRequest request, ClaimsPrincipal user, ChalkerSettings settings, RelaySignIns signIns, RelayLimits limits)
    {
        if (settings.Relay?.Find(brand) is not { } app)
        {
            return NotFound();
        }

        var (body, problem) = await Read<SignInRequest>(request);
        if (body is null)
        {
            return problem!;
        }

        if (!Base64Url.IsValid(body.ProofHash, out var length) || length != SHA256.HashSizeInBytes)
        {
            return BadRequest();
        }

        var athlete = user.AthleteId()!.Value;
        if (!limits.SignIns.TryTake(athlete, SignInsPerHour))
        {
            return TooManyCalls();
        }

        var state = signIns.Begin(athlete, app.Brand, Base64Url.DecodeFromChars(body.ProofHash));
        return Results.Ok(new { consentUrl = app.ConsentUrl(state), state });
    }

    private static IResult Return(string brand, HttpContext context, ChalkerSettings settings, RelaySignIns signIns, RelayCodes codes, IStringLocalizer<Errors> texts)
    {
        if (settings.Relay is not { } relay || relay.Find(brand) is not { } app)
        {
            return NotFound();
        }

        var query = context.Request.Query;
        var state = Single(query["state"]);
        var code = query.ContainsKey("error") ? null : Single(query["code"]);
        code = IsVisibleAscii(code, MaxCodeLength) ? code : null;
        if (!IsVisibleAscii(state, MaxStateLength) || !signIns.Return(state!, app.Brand, withCode: code is not null))
        {
            return new RelayReturnPage(StatusCodes.Status410Gone, texts["Relay.Gone.Title"], texts["Relay.Gone.Body"], null, "");
        }

        // The state is one that we made, the scheme a setting and the code encrypted: nothing here is as the request wrote it.
        var outcome = code is not null ? "code=" + Uri.EscapeDataString(codes.Seal(state!, code))
            : Single(query["error"]) == "access_denied" ? "error=denied" : "error=failed";
        return new RelayReturnPage(StatusCodes.Status200OK, texts["Relay.Back.Title"], texts["Relay.Back.Body"],
            $"{relay.ReturnScheme}:/connected?state={Uri.EscapeDataString(state!)}&{outcome}", texts["Relay.Back.Open"]);
    }

    private static async Task<IResult> Exchange(string brand, HttpRequest request, ClaimsPrincipal user, ChalkerSettings settings, RelaySignIns signIns, RelayCodes codes, RelayClient client)
    {
        if (settings.Relay?.Find(brand) is not { } app)
        {
            return NotFound();
        }

        var (body, problem) = await Read<ExchangeRequest>(request);
        if (body is null)
        {
            return problem!;
        }

        // The proof is that of RFC 7636: 43 to 128 characters.
        if (!IsVisibleAscii(body.State, MaxStateLength) || !IsVisibleAscii(body.Code, MaxSealedLength) || !IsVisibleAscii(body.Proof, 128) || body.Proof!.Length < 43)
        {
            return BadRequest();
        }

        // The sign-in is over before the brand is called: the same code never leaves twice.
        if (codes.Open(body.State!, body.Code!) is not { } code || !signIns.Finish(body.State!, user.AthleteId()!.Value, app.Brand, body.Proof))
        {
            return Error(StatusCodes.Status410Gone, "sign_in_gone");
        }

        return Answer(await client.Exchange(app, code, request.HttpContext.RequestAborted));
    }

    private static async Task<IResult> Renew(HttpRequest request, ClaimsPrincipal user, ChalkerSettings settings, RelayLimits limits, RelayClient client)
    {
        if (settings.Relay?.Withings is not { } app)
        {
            return NotFound();
        }

        var (body, problem) = await Read<RenewalRequest>(request);
        if (body is null)
        {
            return problem!;
        }

        if (!IsToken(body.RenewalToken))
        {
            return BadRequest();
        }

        return limits.Renewals.TryTake(user.AthleteId()!.Value, RenewalsPerHour)
            ? Answer(await client.Renew(app, body.RenewalToken!, request.HttpContext.RequestAborted))
            : TooManyCalls();
    }

    private static IResult Answer(RelayAnswer answer) => answer switch
    {
        { Tokens: { } tokens } => Results.Ok(tokens),
        { Refused: true } => Error(StatusCodes.Status422UnprocessableEntity, "refused"),
        _ => Error(StatusCodes.Status503ServiceUnavailable, "brand_unavailable"),
    };

    /// <summary>The JSON of the body, or the answer that refuses it. Read by hand: the framework may quote it in its logs.</summary>
    internal static async Task<(T? Body, IResult? Problem)> Read<T>(HttpRequest request)
        where T : class
    {
        try
        {
            var buffer = new byte[MaxBodyBytes + 1];
            var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, request.HttpContext.RequestAborted);
            if (length > MaxBodyBytes)
            {
                return (null, Results.StatusCode(StatusCodes.Status413PayloadTooLarge));
            }

            return JsonSerializer.Deserialize<T>(buffer.AsSpan(0, length), JsonSerializerOptions.Web) is { } body ? (body, null) : (null, BadRequest());
        }
        catch (JsonException)
        {
            return (null, BadRequest());
        }
        catch (BadHttpRequestException e)
        {
            // The body stopped before its end, or nothing came any more.
            return (null, Results.StatusCode(e.StatusCode));
        }
    }

    private static string? Single(StringValues values) => values.Count == 1 ? values[0] : null;

    private static IResult NotFound() => Results.StatusCode(StatusCodes.Status404NotFound);

    private static IResult BadRequest() => Results.StatusCode(StatusCodes.Status400BadRequest);

    private static IResult TooManyCalls() => Error(StatusCodes.Status429TooManyRequests, "too_many_calls");

    /// <summary>A code of the relay's own, where <see cref="AppApi"/> has that of the backups or none.</summary>
    private static IResult Error(int status, string error) => Results.Json(new { error }, statusCode: status);

    private sealed record SignInRequest(string? ProofHash);

    private sealed record ExchangeRequest(string? State, string? Code, string? Proof);

    private sealed record RenewalRequest(string? RenewalToken);
}

/// <summary>How often an athlete may ask, in memory.</summary>
internal sealed class RelayLimits(TimeProvider time)
{
    public HourlyLimit SignIns { get; } = new(time);

    public HourlyLimit Renewals { get; } = new(time);
}
