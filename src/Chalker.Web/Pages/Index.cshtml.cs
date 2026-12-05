using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

internal sealed class IndexModel(Clock clock) : PageModel
{
    public DateTimeOffset Today { get; private set; }

    public void OnGet() => Today = clock.Now;
}
