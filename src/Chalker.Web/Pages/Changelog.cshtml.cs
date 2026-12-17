using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>What each version changed, grouped by minor version and by page (ADR 0033, ADR 0050).</summary>
internal sealed class ChangelogModel(ChangelogView view) : PageModel
{
    public string Installed { get; } = AppVersion.Current;

    public ChangelogView View { get; } = view;
}
