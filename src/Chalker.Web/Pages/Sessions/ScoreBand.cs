namespace Chalker.Web.Pages.Sessions;

/// <summary>A session whose result is shown in a band, on its card and on its page (#558), as of <paramref name="Today"/>; the page of a done session shows the rating in « Effort » instead (<paramref name="WithRpe"/> false, #899).</summary>
internal sealed record ScoreBand(IndexModel.Row Row, DateOnly Today, bool WithRpe = true);
