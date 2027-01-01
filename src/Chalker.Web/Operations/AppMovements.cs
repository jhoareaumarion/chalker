using System.Security.Claims;
using Chalker.Domain;
using Chalker.Web.Auth;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>POST /api/v1/movements</c>: a movement or a lift that an athlete added in the app, whose data is asked for as on the
/// site (#1390, ADR 0024). Nothing joins the catalogue of the site, and the issue names nobody.
/// </summary>
internal static class AppMovements
{
    public const int PerHour = 20;

    public static void MapMovements(this IEndpointRouteBuilder routes, ChalkerSettings settings) =>
        routes.MapPost("/api/v1/movements", Ask).RequireAuthorization(AppTokens.MemberPolicy(settings.Auth));

    private static async Task<IResult> Ask(HttpContext context, ClaimsPrincipal user, DataRequests requests, SentMovements sent)
    {
        var (movement, problem) = await AppReports.Read<AddedMovement>(context.Request);
        if (movement is null)
        {
            return problem!;
        }

        if (movement.Id == Guid.Empty || !Movement.IsValidName(movement.Name))
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        return AppReports.Answer(await sent.Once(
            AppReports.Who(user), movement.Id, () => requests.Create(movement.Id, movement.Name!, movement.Lift)));
    }

    private sealed record AddedMovement(Guid Id, string? Name, bool Lift);
}

/// <summary>The movements asked for since the server started, apart from the reports: one does not use up the other's share.</summary>
internal sealed class SentMovements(TimeProvider time) : SentReports(time)
{
    protected override int PerHour => AppMovements.PerHour;
}
