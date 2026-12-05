using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Chalker.Web.Security;

/// <summary>A state-changing request without a valid antiforgery token gets 403, not the framework's 400 (#22, ADR 0004).</summary>
internal sealed class AntiforgeryFailureIsForbidden : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is IAntiforgeryValidationFailedResult)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
