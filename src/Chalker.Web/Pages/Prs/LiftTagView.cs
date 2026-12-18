namespace Chalker.Web.Pages.Prs;

/// <summary>What a 1RM of a Renfo for a lift is told as (#681, mockup #698): an own record, an estimate from another lift, or a starting base. Each has its own sign and a name for a screen reader.</summary>
internal enum LiftSign
{
    Pr,
    Estimate,
    Start,
}

/// <summary>A tag of the picker or the plan page: the sign of <paramref name="Sign"/> and its <paramref name="Text"/>, « 105 kg ».</summary>
internal sealed record LiftTagView(LiftSign Sign, string Text);
