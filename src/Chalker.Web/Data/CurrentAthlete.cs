using Chalker.Web.Auth;

namespace Chalker.Web.Data;

/// <summary>The athlete of the current request, which the ownership filter and the save check use (ADR 0005).</summary>
internal sealed class CurrentAthlete(IHttpContextAccessor http)
{
    /// <summary>Null outside a request (<c>migrate</c>) and for a signed-in user outside the Chalker group.</summary>
    public Guid? Id => http.HttpContext?.User.AthleteId();
}
