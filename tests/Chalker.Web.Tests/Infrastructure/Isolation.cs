using System.Net;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>A resource created by athlete A: every request that reads or changes it, and how A checks it is untouched.</summary>
public sealed record IsolationCase(IReadOnlyList<(HttpMethod Method, string Path)> Requests, Func<HttpClient, Task> AssertUnchangedForOwner);

/// <summary>
/// ADR 0005 and #22: "athlete B cannot read or change athlete A's resource". Every data story from
/// M1 onwards registers an isolation case for each page with an identifier (see IsolationCoverageTests).
/// </summary>
public static class Isolation
{
    /// <summary>
    /// Signs in as athlete A and lets <paramref name="createAsAthleteA"/> create the resource; then signs in as
    /// athlete B and sends every request of the case, each with a valid antiforgery token, expecting 404
    /// every time; then checks as A that the resource is unchanged.
    /// </summary>
    public static async Task AssertOnlyTheOwnerCanReach(this ChalkerFactory app, Func<HttpClient, Task<IsolationCase>> createAsAthleteA)
    {
        var athleteA = await app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var isolationCase = await createAsAthleteA(athleteA);
        Assert.NotEmpty(isolationCase.Requests);

        var athleteB = await app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var token = await athleteB.AntiforgeryToken("/profile");
        foreach (var (method, path) in isolationCase.Requests)
        {
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            if (method != HttpMethod.Get && method != HttpMethod.Head)
            {
                request.Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token)]);
            }

            var response = await athleteB.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"Athlete B got {(int)response.StatusCode} for {method} {path}; expected 404.");
        }

        await isolationCase.AssertUnchangedForOwner(athleteA);
    }
}
