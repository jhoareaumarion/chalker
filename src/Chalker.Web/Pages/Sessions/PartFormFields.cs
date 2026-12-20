using System.Globalization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The fields of a part as the session form would post them, without <c>Parts[i].</c> (ADR 0054): a part the steps did not
/// change is sent back with them, so that nothing it holds is lost. A field added to <see cref="PartForm"/> is added here.
/// </summary>
internal static class PartFormFields
{
    public static IReadOnlyList<string[]> Of(PartForm part)
    {
        var fields = new List<string[]>();
        void Add(string name, string? value) => fields.Add([name, value ?? ""]);
        void Flag(string name, bool value)
        {
            if (value)
            {
                Add(name, "true");
            }
        }

        void List<T>(string name, IReadOnlyList<T> values, Action<string, T> add)
        {
            foreach (var (value, i) in values.Select((value, i) => (value, i)))
            {
                add(string.Create(CultureInfo.InvariantCulture, $"{name}[{i}]"), value);
            }
        }

        void Number(string name, int value) => Add(name, value.ToString(CultureInfo.InvariantCulture));

        Add(nameof(part.Type), part.Type);
        Add(nameof(part.Description), part.Description);
        Add(nameof(part.Times), part.Times);
        Flag(nameof(part.FirstPrSearch), part.FirstPrSearch);
        Flag(nameof(part.Warmup), part.Warmup);
        Add(nameof(part.SourceText), part.SourceText);
        Add(nameof(part.SourceType), part.SourceType);
        Add(nameof(part.BenchmarkKey), part.BenchmarkKey);
        Add(nameof(part.BenchmarkVersion), part.BenchmarkVersion);
        Add(nameof(part.Rest), part.Rest);
        Add(nameof(part.DurationMin), part.DurationMin);
        Add(nameof(part.Rounds), part.Rounds);
        Add(nameof(part.ExtraReps), part.ExtraReps);
        List<string?>(nameof(part.LastRound), part.LastRound, Add);
        Add(nameof(part.LastRoundState), part.LastRoundState);
        Add(nameof(part.CapMin), part.CapMin);
        Add(nameof(part.Outcome), part.Outcome);
        Add(nameof(part.TimeMin), part.TimeMin);
        Add(nameof(part.TimeSec), part.TimeSec);
        Add(nameof(part.RepsMissing), part.RepsMissing);
        Add(nameof(part.RepsAtCap), part.RepsAtCap);
        Add(nameof(part.IntervalSeconds), part.IntervalSeconds);
        Add(nameof(part.IntervalCount), part.IntervalCount);
        Add(nameof(part.TotalReps), part.TotalReps);
        Add(nameof(part.ForceCapMin), part.ForceCapMin);
        Add(nameof(part.Note), part.Note);
        List<string?>(nameof(part.Lifts), part.Lifts, Add);
        List(nameof(part.Sets), part.Sets, (name, set) =>
        {
            Number($"{name}.{nameof(set.Lift)}", set.Lift);
            Add($"{name}.{nameof(set.Reps)}", set.Reps);
            Add($"{name}.{nameof(set.Load)}", set.Load);
            Flag($"{name}.{nameof(set.Warmup)}", set.Warmup);
            Flag($"{name}.{nameof(set.Failed)}", set.Failed);
            Add($"{name}.{nameof(set.Reserve)}", set.Reserve);
            Add($"{name}.{nameof(set.Percent)}", set.Percent);
        });
        List(nameof(part.Movements), part.Movements, Add);
        List(nameof(part.BuyIn), part.BuyIn, Number);
        List(nameof(part.Intervals), part.Intervals, (name, interval) =>
        {
            Number($"{name}.{nameof(interval.Line)}", interval.Line);
            Add($"{name}.{nameof(interval.Value)}", interval.Value);
        });
        List<string?>(nameof(part.BlockRounds), part.BlockRounds, Add);
        List(nameof(part.BlockOf), part.BlockOf, Number);
        List<string?>(nameof(part.Reps), part.Reps, Add);
        // A line saved without a quantity says so: without a field for it, the form gives it the default of its movement.
        List(nameof(part.Qty), [.. part.Qty, .. Enumerable.Range(0, part.Movements.Count).Where(line => part.QuantitiesOf(line).Count == 0).Select(line => new QuantityForm { Line = line })], (name, quantity) =>
        {
            Number($"{name}.{nameof(quantity.Line)}", quantity.Line);
            Add($"{name}.{nameof(quantity.Unit)}", quantity.Unit);
            Add($"{name}.{nameof(quantity.Value)}", quantity.Value);
            Flag($"{name}.{nameof(quantity.Pair)}", quantity.Pair);
            Add($"{name}.{nameof(quantity.Original)}", quantity.Original);
            Flag($"{name}.{nameof(quantity.Warmup)}", quantity.Warmup);
            Add($"{name}.{nameof(quantity.ExtraUnit)}", quantity.ExtraUnit);
            Add($"{name}.{nameof(quantity.ExtraValue)}", quantity.ExtraValue);
            Flag($"{name}.{nameof(quantity.ExtraPair)}", quantity.ExtraPair);
        });
        List(nameof(part.MoreSets), part.MoreSets, (name, set) =>
        {
            Number($"{name}.{nameof(set.Line)}", set.Line);
            Add($"{name}.{nameof(set.Reps)}", set.Reps);
            Add($"{name}.{nameof(set.Unit)}", set.Unit);
            Flag($"{name}.{nameof(set.Pair)}", set.Pair);
            Add($"{name}.{nameof(set.Value)}", set.Value);
            Add($"{name}.{nameof(set.Original)}", set.Original);
            Flag($"{name}.{nameof(set.Warmup)}", set.Warmup);
            Add($"{name}.{nameof(set.ExtraUnit)}", set.ExtraUnit);
            Add($"{name}.{nameof(set.ExtraValue)}", set.ExtraValue);
            Flag($"{name}.{nameof(set.ExtraPair)}", set.ExtraPair);
        });
        return fields;
    }
}
