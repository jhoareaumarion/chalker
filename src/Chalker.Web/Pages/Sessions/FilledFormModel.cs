using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A new session that opens already filled, on its summary (_FilledSteps.cshtml): a copy or a benchmark
/// (<see cref="FilledModel"/>, ADR 0054), or a proposal of Chalker (ADR 0056), which is a <c>Proposing</c> page.
/// </summary>
internal abstract class FilledFormModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases, PartText text) : StepsFormModel(db, clock, catalogue, time, dataRequests, aliases)
{
    protected PartText Text => text;

    public string Title { get; protected set; } = "";

    /// <summary>The same entry in the long form, without script.</summary>
    public abstract string FullUrl { get; }

    /// <summary>What the session starts from, for the script; null on the copy kept for offline use.</summary>
    public string? SessionJson { get; protected set; }

    /// <summary>The partial that says, above the date, what a proposal is based on; null for a session that is not one.</summary>
    public virtual string? Basis => null;

    /// <summary>The partial of what else the proposal was made for, as rows under the date; null when there is nothing.</summary>
    public virtual string? Rows => null;

    /// <summary>
    /// The parts as a plan of them would be saved, which has no score, then as the steps hold it: an older way of writing a
    /// part is read as it is converted at each save (#791). <paramref name="opens"/> is the page it opens on. Null when a rule of today refuses one of them.
    /// </summary>
    protected string? JsonOf(IReadOnlyList<PartForm> forms, string? said, string opens, string? eyebrow = null)
    {
        return PlanOf(forms) is { } plan && StepsOf(plan) is { } parts
            ? System.Text.Json.JsonSerializer.Serialize(new { parts, title = Title, eyebrow, said, opens }, System.Text.Json.JsonSerializerOptions.Web)
            : null;
    }

    /// <summary>The parts of a session as the steps hold them.</summary>
    protected IReadOnlyList<SessionSteps.Part>? StepsOf(Session session) =>
        SessionSteps.Of(session, Choices, lift => (MaxOf(lift), IsEstimated(lift)), part => text.BenchmarkOf(part) is { } of ? text.BenchmarkName(of.Benchmark, of.Version) : null);

    /// <summary>The session a plan of these parts would be; null when a rule refuses one of them.</summary>
    protected Session? PlanOf(IReadOnlyList<PartForm> forms)
    {
        var (input, _) = SessionInput.Validate(LocalNow.AddDays(1), null, [.. forms.Select(p => p.ToFields(Choices))], LocalNow, planned: true, canPlan: true, Benchmarks);
        return input is null ? null : Session.Create(input, Now);
    }
}
