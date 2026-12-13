using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>What each version changed (ADR 0033).</summary>
internal sealed class ChangelogModel : PageModel
{
    public string Installed { get; } = AppVersion.Current;

    /// <summary>The entries by day, newest first.</summary>
    public IReadOnlyList<IGrouping<DateOnly, ChangelogEntry>> Days { get; } =
        [.. Changelog.Entries.GroupBy(e => e.Date).OrderByDescending(d => d.Key)];
}
