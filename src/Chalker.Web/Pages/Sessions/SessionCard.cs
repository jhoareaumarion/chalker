namespace Chalker.Web.Pages.Sessions;

/// <summary>A session's card on a list: <paramref name="Number"/> is its place in the list (its anchor), <paramref name="Best"/> tags it « Meilleur » (#9).</summary>
internal sealed record SessionCard(IndexModel.Row Row, int Number, DateOnly Today, bool Best = false);
