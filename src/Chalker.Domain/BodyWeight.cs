using System.Globalization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>
/// A weight of the athlete on a day (#828, ADR 0057), typed or received from Withings (#833, ADR 0058). One typed weight
/// a day: another typed for the same day takes its place. Received weigh-ins are kept beside it, several a day if need be.
/// </summary>
public sealed class BodyWeight
{
    /// <summary>The <see cref="Source"/> of a weigh-in received from Withings, through Open Wearables.</summary>
    public const string Withings = "withings";

    /// <summary>For EF Core, which reads the properties.</summary>
    private BodyWeight()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    /// <summary>Null only for a received weigh-in the athlete deleted: its row stays so that it does not come back.</summary>
    public decimal? WeightKg { get; private set; }

    /// <summary>Null for a typed weight, <see cref="Withings"/> for a received one.</summary>
    public string? Source { get; private set; }

    /// <summary>The instant of a received weigh-in, which recognises it at the next read; null for a typed weight.</summary>
    public DateTimeOffset? SourceAt { get; private set; }

    /// <summary>The body composition the scale estimated; received only, never typed.</summary>
    public decimal? FatMassKg { get; private set; }

    public decimal? MuscleMassKg { get; private set; }

    public bool Received => Source is not null;

    /// <summary>A received weigh-in the athlete deleted: shown nowhere, never received again.</summary>
    public bool Deleted => WeightKg is null;

    /// <summary>The share of fat in the weight, to the whole number; worked out, never stored.</summary>
    public int? FatPercent => FatMassKg is { } fat && WeightKg is { } weight ? (int)Math.Round(fat / weight * 100, MidpointRounding.AwayFromZero) : null;

    public DateOnly MeasuredOn { get; private set; }

    /// <summary>The wall-clock time, as for a session (ADR 0018). Null for a weight typed for a past day: it is not known.</summary>
    public TimeOnly? MeasuredAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>A weight typed by the athlete, with input already checked by <see cref="BodyWeightInput.Validate"/>.</summary>
    /// <param name="local">Now, in the athlete's zone.</param>
    public static BodyWeight Typed(BodyWeightInput.Valid input, DateTimeOffset local)
    {
        var now = local.ToUniversalTime();
        var weight = new BodyWeight { Id = Guid.CreateVersion7(now), CreatedAt = now };
        weight.Correct(input, local);
        return weight;
    }

    /// <summary>A weigh-in received from Withings, at the wall-clock time of the scale.</summary>
    public static BodyWeight Receive(ReceivedWeighIn weighIn, DateTimeOffset now)
    {
        var weight = new BodyWeight { Id = Guid.CreateVersion7(now), CreatedAt = now.ToUniversalTime(), Source = Withings, SourceAt = weighIn.At.ToUniversalTime() };
        weight.Take(weighIn, now);
        return weight;
    }

    /// <summary>
    /// Takes the values received again for this weigh-in, when they changed (a correction at Withings). A weigh-in the
    /// athlete deleted stays deleted. True when something changed.
    /// </summary>
    public bool Update(ReceivedWeighIn weighIn, DateTimeOffset now)
    {
        var (on, at) = WallClock(weighIn.At);
        if (Deleted || (WeightKg, FatMassKg, MuscleMassKg, MeasuredOn, MeasuredAt) == (weighIn.WeightKg, weighIn.FatMassKg, weighIn.MuscleMassKg, on, at))
        {
            return false;
        }

        Take(weighIn, now);
        return true;
    }

    private void Take(ReceivedWeighIn weighIn, DateTimeOffset now)
    {
        var (on, at) = WallClock(weighIn.At);
        (WeightKg, FatMassKg, MuscleMassKg, MeasuredOn, MeasuredAt, UpdatedAt) = (weighIn.WeightKg, weighIn.FatMassKg, weighIn.MuscleMassKg, on, at, now.ToUniversalTime());
    }

    /// <summary>Deletes a received weigh-in: it loses its values and keeps its instant, so that the next read skips it.</summary>
    public void Forget(DateTimeOffset now) => (WeightKg, FatMassKg, MuscleMassKg, UpdatedAt) = (null, null, null, now.ToUniversalTime());

    /// <summary>The day and time on the scale's clock, to the second.</summary>
    private static (DateOnly On, TimeOnly At) WallClock(DateTimeOffset at) =>
        (DateOnly.FromDateTime(at.DateTime), new TimeOnly(at.Hour, at.Minute, at.Second));

    /// <summary>Corrects the weight or its day. A weight that stays on its day keeps its time.</summary>
    /// <param name="local">Now, in the athlete's zone.</param>
    public void Correct(BodyWeightInput.Valid input, DateTimeOffset local)
    {
        if (input.MeasuredOn != MeasuredOn)
        {
            MeasuredAt = input.MeasuredOn == DateOnly.FromDateTime(local.DateTime) ? new TimeOnly(local.Hour, local.Minute) : null;
        }

        (WeightKg, MeasuredOn, UpdatedAt) = (input.WeightKg, input.MeasuredOn, local.ToUniversalTime());
    }
}

/// <summary>
/// A weigh-in as Open Wearables gives it, values grouped by instant (ADR 0058). <see cref="At"/> carries the offset of
/// the scale, which gives its wall-clock time. Values are in kg, rounded to 2 decimals.
/// </summary>
public sealed record ReceivedWeighIn(DateTimeOffset At, decimal WeightKg, decimal? FatMassKg, decimal? MuscleMassKg)
{
    /// <summary>The weigh-ins in the values of one read: one per instant, those without a weight left out. A value out of
    /// the bounds the database holds leaves its weigh-in out, and is counted.</summary>
    public static (IReadOnlyList<ReceivedWeighIn> WeighIns, int OutOfRange) Group(IEnumerable<ReceivedValue> values)
    {
        var weighIns = new List<ReceivedWeighIn>();
        var outOfRange = 0;
        foreach (var instant in values.GroupBy(v => v.At.UtcDateTime))
        {
            decimal? Value(string type) => instant.LastOrDefault(v => v.Type == type) is { } v ? Round(v.Value) : null;
            if (Value(ReceivedValue.Weight) is not { } weight)
            {
                continue;
            }

            var (fat, muscle) = (Value(ReceivedValue.FatMass), Value(ReceivedValue.MuscleMass));
            if (weight is < BodyWeightInput.MinKg or > BodyWeightInput.MaxKg || fat is < 0 or > BodyWeightInput.MaxKg || muscle is < 0 or > BodyWeightInput.MaxKg)
            {
                outOfRange++;
                continue;
            }

            weighIns.Add(new(instant.First().At, weight, fat, muscle));
        }

        return (weighIns, outOfRange);
    }

    /// <summary>To 2 decimals; null for a value no column can hold.</summary>
    private static decimal? Round(double value) =>
        double.IsFinite(value) && Math.Abs(value) < 1_000_000 ? Math.Round((decimal)value, 2, MidpointRounding.AwayFromZero) : null;
}

/// <summary>One value of a weigh-in, as Open Wearables gives it: its instant, with the scale's offset, its type and its value in kg.</summary>
public sealed record ReceivedValue(DateTimeOffset At, string Type, double Value)
{
    public const string Weight = "weight";

    public const string FatMass = "body_fat_mass";

    public const string MuscleMass = "skeletal_muscle_mass";
}

/// <summary>What can be wrong with the weight form. Codes, not sentences: the page picks the French text.</summary>
public enum BodyWeightError
{
    WeightInvalid,
    DateRequired,
    DateInFuture,
}

/// <summary>The rules of the weight form (#828), on the values as typed.</summary>
public static partial class BodyWeightInput
{
    /// <summary>The weights accepted: there to catch a typing error (ADR 0057).</summary>
    public const int MinKg = 20;

    public const int MaxKg = 300;

    public sealed record Valid(decimal WeightKg, DateOnly MeasuredOn);

    /// <summary>Reads a weight in kg, comma or point, with one decimal at most. Null when it is not one, or out of bounds.</summary>
    public static decimal? Read(string? text) =>
        text?.Trim() is { } typed && Pattern().IsMatch(typed)
        && decimal.Parse(typed.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) is >= MinKg and <= MaxKg and var kg ? kg : null;

    public static (Valid? Value, IReadOnlyList<BodyWeightError> Errors) Validate(string? weight, DateOnly? measuredOn, DateOnly today)
    {
        var errors = new List<BodyWeightError>();
        var kg = Read(weight);
        if (kg is null)
        {
            errors.Add(BodyWeightError.WeightInvalid);
        }

        if (measuredOn is null)
        {
            errors.Add(BodyWeightError.DateRequired);
        }
        else if (measuredOn > today)
        {
            errors.Add(BodyWeightError.DateInFuture);
        }

        return errors.Count > 0 ? (null, errors) : (new Valid(kg!.Value, measuredOn!.Value), errors);
    }

    [GeneratedRegex(@"^[0-9]{2,3}([.,][0-9])?$")]
    private static partial Regex Pattern();
}
