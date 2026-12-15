using System.Net.Http.Headers;

namespace Chalker.Web.Operations;

/// <summary>Creates an issue in the feedback repository through the GitHub REST API (ADR 0024), with the labels it is given: "bug" for a bug report, "data-request" for a movement to add to the data (#418).</summary>
internal sealed class GitHubIssues(HttpClient http, ChalkerSettings settings, ILogger<GitHubIssues> logger)
{
    /// <summary>False when GitHub refused or could not be reached. The log never carries the title or the body.</summary>
    public async Task<bool> Create(string title, string body, string[] labels, CancellationToken cancellationToken = default)
    {
        var bugReport = settings.BugReport!;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://api.github.com/repos/{bugReport.Repository}/issues"))
        {
            Content = JsonContent.Create(new { title, body, labels }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bugReport.Token);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.UserAgent.ParseAdd("Chalker");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            logger.LogError("Issue not created: GitHub answered {Status}", (int)response.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            logger.LogError("Issue not created: GitHub cannot be reached ({Reason})", e.GetType().Name);
        }

        return false;
    }
}
