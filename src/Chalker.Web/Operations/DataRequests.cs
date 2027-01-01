using System.Globalization;

namespace Chalker.Web.Operations;

/// <summary>
/// Asks the operator, through an issue labelled "data-request" in the feedback repository, to give a movement an athlete
/// added its muscle levels and the rest of the data (#418, ADR 0024). Without a token nothing is posted. The request is
/// made once, right after the movement is saved: the unique name means a movement is created once. A request of the site
/// lost to an outage is not retried; the log has the movement id. The app keeps its own until they are taken (AppMovements).
/// </summary>
internal sealed class DataRequests(GitHubIssues issues, ChalkerSettings settings, TimeProvider time, ILogger<DataRequests> logger)
{
    private static readonly string[] Labels = ["data-request"];
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <summary>Never throws: the movement is saved and the athlete's page does not depend on the issue. No athlete name, address or id goes out.</summary>
    public async Task Request(Guid movementId, string name, bool isLift)
    {
        if (settings.BugReport is not null)
        {
            await Create(movementId, name, isLift);
        }
    }

    /// <summary>Whether the issue was created. Never throws. Only with a token.</summary>
    public async Task<bool> Create(Guid movementId, string name, bool isLift)
    {
        try
        {
            using var limit = new CancellationTokenSource(Limit);
            var title = $"Add movement: {OneLine(name)}";
            if (await issues.Create(title, Body(name, isLift), Labels, limit.Token))
            {
                return true;
            }

            logger.LogWarning("Data request not created for movement {MovementId}", movementId);
        }
        catch (Exception e)
        {
            logger.LogWarning("Data request not created for movement {MovementId} ({Reason})", movementId, e.GetType().Name);
        }

        return false;
    }

    private string Body(string name, bool isLift)
    {
        // The name is typed by an athlete: in a code block, so that an @name notifies nobody and nothing is rendered.
        // A fence longer than any run of tildes in the name cannot be closed by it.
        var line = OneLine(name);
        var fence = new string('~', Math.Max(3, LongestRun(line, '~') + 1));
        var date = time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"""
            An athlete added a movement to the catalogue. It has no muscle levels yet.

            {fence}text
            {line}
            {fence}

            - Lift: {(isLift ? "yes" : "no")}
            - Added on (UTC): {date}
            """;
    }

    private static string OneLine(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static int LongestRun(string text, char c)
    {
        int longest = 0, run = 0;
        foreach (var x in text)
        {
            run = x == c ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }
}
