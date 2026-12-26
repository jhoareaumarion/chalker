using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>What waits on the phone to be sent (#196). The server knows none of it: the page is its frame.</summary>
[AlwaysOpen]
internal sealed class OutboxModel : PageModel;
