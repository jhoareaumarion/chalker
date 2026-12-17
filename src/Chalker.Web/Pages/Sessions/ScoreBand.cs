namespace Chalker.Web.Pages.Sessions;

/// <summary>A session whose result is shown in a band, on its card and on its page (#558), as of <paramref name="Today"/>.</summary>
internal sealed record ScoreBand(IndexModel.Row Row, DateOnly Today);
