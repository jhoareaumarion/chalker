using System.Globalization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>A weight of the athlete on a day (#828, ADR 0057). One typed weight a day: another for the same day takes its place.</summary>
public sealed class BodyWeight
{
    /// <summary>For EF Core, which reads the properties.</summary>
    private BodyWeight()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public decimal WeightKg { get; private set; }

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
