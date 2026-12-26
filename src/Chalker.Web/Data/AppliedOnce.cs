using Chalker.Domain;
using Chalker.Web.Auth;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Data;

/// <summary>
/// The server's side of the outbox (#195). A post that names its operation is applied at most once: the
/// identifier is written in the same transaction as the change. A post sent by the outbox script also gets an
/// answer a script can read: 204 and the address to go to when applied, 422 with the form when refused.
/// </summary>
internal sealed class AppliedOnce(ChalkerDbContext db, TimeProvider time) : IAsyncPageFilter
{
    /// <summary>The header of a post sent by the script; no redirect to Keycloak is answered to it.</summary>
    public const string Header = "Chalker-Replay";

    /// <summary>The header of a post that waited in the outbox before it was sent (#269).</summary>
    public const string Queued = "Chalker-Queued";

    /// <summary>The form field that names the operation.</summary>
    public const string Field = "Operation";

    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        // An error page shown in place of the answer (403, 500) keeps its own status.
        var errorPage = context.HttpContext.Features.Get<IStatusCodeReExecuteFeature>() is not null
            || context.HttpContext.Features.Get<IExceptionHandlerFeature>() is not null;
        if (errorPage || !HttpMethods.IsPost(request.Method) || !request.HasFormContentType || context.HttpContext.User.AthleteId() is not { } athlete
            || !Guid.TryParse(request.Form[Field], out var operation))
        {
            await next();
            return;
        }

        var replay = request.Headers.ContainsKey(Header);
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The athlete's row before any other, as the save and the reset take it (#1139). The operation refers to the athlete, so
        // writing it holds their row in a weaker way: a reset could then come in between, and each wait for the other.
        await db.Athletes.Where(a => a.Id == athlete).ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone));
        // Then the operation, before the change: sent twice at once, the second is known here, once the first has finished.
        db.Add(new AppliedOperation(operation, time.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Result = replay ? new NoContentResult() : new RedirectResult("/");
            return;
        }

        var executed = await next();
        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            return;
        }

        if (executed.Result is RedirectResult redirect)
        {
            await transaction.CommitAsync();
            if (replay)
            {
                context.HttpContext.Response.Headers["Chalker-Location"] = redirect.Url;
                executed.Result = new NoContentResult();
            }
        }
        else if (replay && executed.Result is PageResult page)
        {
            page.StatusCode = StatusCodes.Status422UnprocessableEntity;
        }
    }
}
