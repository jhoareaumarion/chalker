using Chalker.Domain;

namespace Chalker.Web.Pages;

/// <summary>
/// What the four tiles of « Forme » read (#1005, ADR 0064 section 3). <paramref name="Reading"/> is the nights' bands
/// (null before they are active, then <paramref name="Wait"/> says how many nights are missing); <paramref name="Nights"/>
/// the last 7 nights; both null without a watch app, which shows « Séances » and « Charge 7 j » only.
/// </summary>
internal sealed record Forme(Regularity Regularity, LoadTrend Load, bool Watch, NightReading? Reading, NightWait? Wait, NightsWeek? Nights, IReadOnlyList<string> Providers);
