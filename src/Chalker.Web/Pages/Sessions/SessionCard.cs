namespace Chalker.Web.Pages.Sessions;

/// <summary>A session's card on a list: <paramref name="Number"/> is its place in the list (its anchor, none on the home page), <paramref name="Best"/> tags it « Meilleur » (#9), <paramref name="HeadingTag"/> is the level of its title: the home page's blocks are <c>h2</c> (#610). <paramref name="RateButton"/> ends the card with the button that asks to rate it, in place of the chip of its score band (#611).</summary>
internal sealed record SessionCard(IndexModel.Row Row, int? Number, DateOnly Today, bool Best = false, string HeadingTag = "h2", bool RateButton = false);
