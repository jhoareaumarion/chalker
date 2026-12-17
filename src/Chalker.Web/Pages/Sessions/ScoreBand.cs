namespace Chalker.Web.Pages.Sessions;

/// <summary>A session whose result is shown in a band, on its card and on its page (#558), as of <paramref name="Today"/>. <paramref name="AskChip"/> is false where the card asks to rate with a button of its own (#611).</summary>
internal sealed record ScoreBand(IndexModel.Row Row, DateOnly Today, bool AskChip = true);
