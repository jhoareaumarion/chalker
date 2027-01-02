using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>POST /api/v1/reports</c>: the report of a bug from the app (#1134). Any member can send one, an athlete of the site or
/// not. Neither the title, the description nor the diagnosis is ever logged or stored.
/// </summary>
internal static class AppReports
{
    public const int PerHour = 5;
    public const int DiagnosisMaxLength = 8000;
    private const int MaxBodyBytes = 64 * 1024;

    public static void MapReports(this IEndpointRouteBuilder routes, ChalkerSettings settings) =>
        routes.MapPost("/api/v1/reports", Report).RequireAuthorization(AppTokens.MemberPolicy(settings.Auth));

    private static async Task<IResult> Report(
        HttpContext context, ClaimsPrincipal user, ChalkerDbContext db, GitHubIssues issues, SentReports sent, TimeProvider time)
    {
        var (report, problem) = await Read<AppReport>(context.Request);
        if (report is null)
        {
            return problem!;
        }

        var title = BugReports.Title(report.Title);
        var description = BugReports.Description(report.Description);
        var diagnosis = (report.Diagnosis ?? "").ReplaceLineEndings("\n").Trim();
        if (report.Id == Guid.Empty || BugReports.IsTitleRefused(title) || BugReports.IsDescriptionRefused(description)
            || diagnosis.Length > DiagnosisMaxLength)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        // A member who has no logbook on the site has no athlete: their account at Keycloak says who they are.
        var athlete = user.AthleteId();
        var account = Account(user);
        var name = athlete is { } id
            ? await db.Athletes.Where(a => a.Id == id).Select(a => a.DisplayName).SingleAsync(context.RequestAborted)
            : "A member without a logbook on the site";

        return Answer(await sent.Once(Who(user), report.Id, () => BugReports.Create(
            issues,
            title,
            description,
            name,
            [
                ("Sent from", "Android app"),
                ("Sent at (UTC)", BugReports.SentAt(time)),
                ("App version", report.AppVersion),
                ("Android version", report.AndroidVersion),
                ("Phone model", report.PhoneModel),
                ("Athlete id", athlete?.ToString() ?? $"none (account {account})"),
                ("Report id", report.Id.ToString()),
                ("Chalker version", AppVersion.Current),
                ("Trace id", BugReports.TraceId(context)),
            ],
            diagnosis)));
    }

    private static string Account(ClaimsPrincipal user) => user.FindFirst(ChalkerClaims.Subject)!.Value;

    /// <summary>Who sends, for the limit: the athlete, or the account of a member who has none.</summary>
    public static Guid Who(ClaimsPrincipal user) =>
        user.AthleteId() ?? new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(Account(user))).AsSpan(0, 16));

    public static IResult Answer(SentReport sent) => sent switch
    {
        SentReport.Created => Results.NoContent(),
        SentReport.TooMany => Error(StatusCodes.Status429TooManyRequests, "too_many_reports"),
        // Not 503: the app tells a GitHub out of reach from a server that is.
        _ => Error(StatusCodes.Status424FailedDependency, "github_unavailable"),
    };

    /// <summary>The JSON of the body, or the answer that refuses it. Read by hand: the framework may quote it in its logs.</summary>
    public static async Task<(T? Value, IResult? Problem)> Read<T>(HttpRequest request)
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

            return JsonSerializer.Deserialize<T>(buffer.AsSpan(0, length), JsonSerializerOptions.Web) is { } value
                ? (value, null)
                : (null, Results.StatusCode(StatusCodes.Status400BadRequest));
        }
        catch (JsonException)
        {
            return (null, Results.StatusCode(StatusCodes.Status400BadRequest));
        }
        catch (BadHttpRequestException e)
        {
            return (null, Results.StatusCode(e.StatusCode));
        }
    }

    private static IResult Error(int status, string error) => Results.Json(new { error }, statusCode: status);

    private sealed record AppReport(
        Guid Id, string? Title, string? Description, string? Diagnosis, string? AppVersion, string? AndroidVersion, string? PhoneModel);
}

internal enum SentReport
{
    Created,
    TooMany,
    Failed,
}

/// <summary>
/// The reports sent since the server started, in memory: one that the app sends again, its answer lost, makes no second
/// issue. And how often an athlete may report.
/// </summary>
internal class SentReports(TimeProvider time)
{
    private static readonly TimeSpan Kept = TimeSpan.FromDays(1);

    private readonly HourlyLimit _limit = new(time);
    private readonly ConcurrentDictionary<(Guid Who, Guid Report), (DateTimeOffset At, Lazy<Task<SentReport>> Sending)> _sent = new();

    protected virtual int PerHour => AppReports.PerHour;

    public async Task<SentReport> Once(Guid who, Guid report, Func<Task<bool>> create)
    {
        var now = time.GetUtcNow();
        foreach (var old in _sent.Where(s => now - s.Value.At >= Kept).ToList())
        {
            _sent.TryRemove(old);
        }

        var mine = _sent.GetOrAdd((who, report), _ => (now, new Lazy<Task<SentReport>>(() => Send(who, create))));
        var result = await mine.Sending.Value;
        if (result != SentReport.Created)
        {
            // Nothing was created: the same report may be tried again.
            _sent.TryRemove(KeyValuePair.Create((who, report), mine));
        }

        return result;
    }

    private async Task<SentReport> Send(Guid who, Func<Task<bool>> create) =>
        !_limit.TryTake(who, PerHour) ? SentReport.TooMany
        : await create() ? SentReport.Created
        : SentReport.Failed;
}
