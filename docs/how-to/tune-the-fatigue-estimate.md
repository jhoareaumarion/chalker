# Tune the fatigue estimate

The "Fatigue estimée" map of the home page rests on a half-life, a number of days and three thresholds ([ADR 0036](../explanation/adr/0036-estimated-muscle-fatigue.md)). They are conventions, to adjust to what athletes feel.

## Choose what to change

| Athletes say | Change |
| --- | --- |
| Muscles stay coloured after they feel recovered | A shorter half-life |
| Muscles lose their colour while still sore | A longer half-life |
| Too much is high on the day of a session | Higher thresholds |
| A hard session barely shows | Lower thresholds |

A longer half-life may need more days: keep what is left after them small, `0.5 ^ (days / half-life)`, about 4 % today.

Change one value at a time, so that its effect can be judged.

## Change it

1. Open an issue that says what was observed.
2. Edit the constants of `src/Chalker.Domain/MuscleFatigue.cs`. Leave `SessionMuscles.Thresholds` alone unless the session maps must change too.
3. Run `dotnet test`. `MuscleFatigueTests` and `HomeFatigueTests` expect the current values: update the cases that no longer hold, and check that each new expectation is what you meant.
4. In [the research page](../reference/muscle-fatigue.md#values), update the values in use and add a row to the history, with the date, the reason and the issue. In the same page, update the share left per day and what rests on what.
5. If the number of days changes, update the texts that name it: `Fatigue.Source` and `Fatigue.None` in `Prs.fr.resx`, and the [features](../reference/features.md).
6. Open a pull request.

Nothing is stored, so the new values apply to past sessions as soon as they are deployed.
