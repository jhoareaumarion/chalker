using System.Reflection;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The constants that several rules use, by the name of their class and theirs.</summary>
internal sealed class Constants : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of(typeof(Kilograms), "Max");
        yield return Of(typeof(PartMovement), "MaxPerPart", "MaxSets", "MaxReps");
        yield return Of(typeof(Prescription), "Base", "Strength", "Power", "Lift", "DropLift");
        yield return Of(typeof(RenfoPlanner), "LiftWarmupRestSeconds", "WarmupSeconds", "HoldSeconds", "MaxHoldSeconds", "SetSeconds", "SetupSeconds", "LoadedHolds");
        yield return Of(typeof(RepMaxRecord), "RepChoices");
        yield return Of(typeof(SessionPart), "DescriptionMaxLength", "MaxTimes", "MaxBlockRounds");
        yield return Of(typeof(Standards), "BoxCm", "DumbbellKg", "KettlebellKg", "DefaultBoxCm", "DefaultDumbbellKg", "DefaultKettlebellKg");
        yield return Of(typeof(StrengthPart), "MaxSets");
        yield return Of(typeof(StrengthSet), "MaxReps");
        yield return Of(typeof(WearableRecord), "Polar", "Garmin", "Workout", "Night");
        yield return new("Quantity", new { type = "Quantity" }, () => new { units = Quantity.Units.Select(u => new { u.Unit, u.Code }) });
    }

    private static Case Of(Type type, params string[] names) => new(type.Name, new { type = type.Name }, () =>
        names.ToDictionary(name => name, name => type.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)));
}
