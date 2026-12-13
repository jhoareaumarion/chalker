using System.Net.Http.Headers;

namespace Chalker.Web.Operations;

/// <summary>Creates an issue labelled "bug" in the feedback repository through the GitHub REST API (ADR 0024).</summary>
internal sealed class GitHubIssues(HttpClient http, ChalkerSettings settings, ILogger<GitHubIssues> logger)
{
    private static readonly string[] BugLabels = ["bug"];

    /// <summary>False when GitHub refused or could not be reached. The log never carries the report.</summary>
    public async Task<bool> Create(string title, string body)
    {
        var bugReport = settings.BugReport!;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://api.github.com/repos/{bugReport.Repository}/issues"))
        {
            Content = JsonContent.Create(new { title, body, labels = BugLabels }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bugReport.Token);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.UserAgent.ParseAdd("Chalker");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        try
        {
            using var response = await http.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            logger.LogError("Bug report not sent: GitHub answered {Status}", (int)response.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            logger.LogError("Bug report not sent: GitHub cannot be reached ({Reason})", e.GetType().Name);
        }

        return false;
    }
}
