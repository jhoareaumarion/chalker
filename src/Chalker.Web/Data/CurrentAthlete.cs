using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Security;

namespace Chalker.Web.Data;

/// <summary>The athlete of the current request, which the ownership filter and the save check use (ADR 0005).</summary>
internal sealed class CurrentAthlete
{
    private readonly IHttpContextAccessor? _http;
    private readonly Guid? _actingFor;

    public CurrentAthlete(IHttpContextAccessor http) => _http = http;

    private CurrentAthlete(Guid athleteId) => _actingFor = athleteId;

    /// <summary>For work outside a request, which acts for one athlete at a time (ADR 0031).</summary>
    public static CurrentAthlete For(Guid athleteId) => new(athleteId);

    /// <summary>The athlete acts by themselves: false for what the site does for them.</summary>
    public bool IsOfRequest => _actingFor is null;

    /// <summary>What the request is about to change: the page says so when it is not the logbook (#1139).</summary>
    public SiteChange Change => _http?.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<ChangesAttribute>()?.Change ?? SiteChange.Logbook;

    /// <summary>Null outside a request (<c>migrate</c>) and for a signed-in user outside the Chalker group.</summary>
    public Guid? Id => _actingFor ?? _http?.HttpContext?.User.AthleteId();
}
