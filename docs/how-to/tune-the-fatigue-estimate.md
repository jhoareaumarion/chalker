# Tune the fatigue estimate

The "Fatigue estimée" map of the home page rests on a half-life, a number of days and three thresholds ([ADR 0036](../explanation/adr/0036-estimated-muscle-fatigue.md)). They are conventions, to adjust to what athletes feel.

## Choose what to change

| Athletes say | Change |
| --- | --- |
| Muscles stay coloured after they feel recovered | A shorter half-life |
| Muscles lose their colour while still sore | A longer half-life |
| Too much is high on the day of a session | Higher thresholds |
| A hard session barely shows | Lower thresholds |

A longer half-life may need more days: keep what is left after them small, `0.5 ^ (days / half-life)`: under 1 % in the app today, about 4 % on the site.

Change one value at a time, so that its effect can be judged.

## Change it

1. Open an issue that says what was observed.
2. In the app, edit the constants of `app/src/rules/muscle-fatigue.ts`. The site is frozen: its constants, in `src/Chalker.Domain/MuscleFatigue.cs`, only change for a blocking bug. Leave the thresholds of the session maps alone unless the maps must change too.
3. Run `npm test` in `app/`. The tests of `muscle-fatigue.test.ts` expect the values of the app: update those that no longer hold, and check that each new expectation is what you meant. The comparison with the C# gives the estimate the half-life of the site: do the same for any other value that the two no longer share, and [list the difference](port-a-rule-to-the-app.md#when-the-two-disagree). No case is dropped or edited.
4. In [the research page](../reference/muscle-fatigue.md#values), update the values in use and add a row to the history, with the date, the reason and the issue. In the same page, update the share left per day and what rests on what.
5. Update the [features](../reference/features.md). If the number of days changes, also update the texts that name it: `Fatigue.Source` and `Fatigue.None` in `app/src/texts/muscles.fr.json`.
6. Open a pull request.

Nothing is stored, so the new values apply to past sessions as soon as they are deployed.
