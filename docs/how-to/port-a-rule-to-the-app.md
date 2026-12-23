# Port a rule to the app

The app computes everything on the phone, in TypeScript, and the C# of the site is the reference ([ADR 0066](../explanation/adr/0066-local-first-app.md)). Both run the same made-up cases: a C# command writes what the rules receive and what they give, and the tests of the app must find the same.

| | |
| --- | --- |
| `app/src/rules/<subject>.ts` | the ported rule |
| `app/tests/rules/<subject>.test.ts` | its comparison, and the C# tests worth porting |
| `comparison/Chalker.Comparison/Subjects/<Subject>.cs` | the cases, in C# |
| `comparison/cases/<subject>.json` | what the command wrote: never edited by hand |

One subject is one class of `Chalker.Domain`, or a few that go together. It has its own files and there is no list to complete, so several ports can go on at the same time. The example to copy is the 1RM: `OneRepMaxes` and `SetEfforts`.

## Steps

1. **Read the C#**, its tests and the places that call it. Port what the rule does, not what its comment says.
2. **Write the cases**: a class deriving from `Subject` in `Subjects/`. Its name with dashes is the name of the file.

   ```csharp
   internal sealed class OneRepMaxes : Subject
   {
       protected override IEnumerable<Case> Cases()
       {
           yield return new("No record at all", new { liftId, records, ratios, asOf }, () => Domain.OneRepMaxes.Of(liftId, records, ratios, asOf));
       }
   }
   ```

   - Each case is a sentence, an input and the call. Input and result are objects with names; a tuple is refused.
   - `MadeUp` gives movements, records, sessions and plans. `MadeUp.Session` checks its parts as the form of the site does and writes the session ready made, so the form need not be ported first. What only your subject needs stays in your file: `MadeUp` is shared by every subject.
   - Cover each branch: every type of part, no history at all, each limit and the value on each side of it, results that fall exactly on a half before a rounding, equal values that need the next criterion of a sort, the days before and after midnight.
   - Made-up data only, no real athlete's.
3. **Write the files**: `dotnet run --project comparison/Chalker.Comparison`. Read the result: it is what the site does today. Only your file must change.
4. **Port the rule** in `app/src/rules/`. A module there imports only the others: no React, database, browser or network. The lint and `npm run typecheck` refuse the rest.
5. **Compare**, from `app/`:

   ```ts
   compare("one-rep-maxes", ({ liftId, records, ratios, asOf }: Input) => oneRepMax(liftId, records, ratios, asOf));
   ```

   The input arrives with its decimals as `Decimal`. The result must be strictly the same: `null` where the C# has null, never `undefined`. A subject written by the C# and compared nowhere fails the tests.
6. **Check that the cases see an error**: change a comparison, a limit, a rounding and a sort of your port one after the other, and run `npm test` each time. When nothing fails, a case is missing. The first port passed with the wrong rounding until a case fell on a half.
7. Run everything (`CLAUDE.md`), and `dotnet run --project comparison/Chalker.Comparison -- check` as CI does.

## Numbers

| In C# | In the app |
| --- | --- |
| `decimal` | `Decimal` (`decimal.ts`). A load is never a `number`. |
| `102.5m`, `30m` | `Decimal.of("102.5")`, `Decimal.of(30)` |
| `a + b`, `a - b`, `a * b`, `a / b`, `a % b` | `a.plus(b)`, `minus`, `times`, `dividedBy`, `remainder`, **in the same order as the C#** |
| `a == b`, `a < b`, `a > b`, `OrderBy` | `a.equals(b)`, `a.lessThan(b)`, `a.greaterThan(b)`, `sort((x, y) => x.compare(y))` |
| `Math.Round(a)`, `Math.Round(a, 2)`, `decimal.Round` | `a.round(0, "toEven")`, `a.round(2, "toEven")`: the default of C# is a half to the even number |
| `Math.Round(a, 2, MidpointRounding.AwayFromZero)` | `a.round(2, "awayFromZero")` |
| `Math.Floor(a)`, `(int)a` | `a.floor()`, `a.toInteger()` |
| `(decimal)aDouble` | `Decimal.fromDouble(x)` |
| `int`, `short`, `double` | `number`. An `int` division is `Math.trunc(a / b)` |
| `Math.Round` on a double | `roundToEven`, `roundAwayFromZero` (`round.ts`), never `Math.round` |

`Decimal` does what .NET does, digit for digit. A division such as `/ 30` is rounded to 28 decimals or 96 bits, and rules that round down afterwards depend on that last digit: 7.5 kg x 2 taken to a 1RM and back gives 7.4999… and so 5 kg. Exact fractions give 7.5. That is also why the order of the operations is kept.

`Math.Sqrt` gives the same double in both. `Math.Exp` and `Math.Log` differ in the last bit about once in ten, and `Math.Pow` may. For the results that come from them, and only for those, name the properties: `compare("night-bands", rule, { approximate: ["rmssd"] })`. Their numbers may then differ by 1 part in 10^12; everything else stays strict. If `check` then disagrees between your computer and CI on such a number, round it to 9 decimals in the subject and in the test.

## How a case is written

Properties in camelCase, enums by their C# name (`"fromThreeRepMax"`), a part of a session with its `type` as in the database.

| Value | In the file | In the test |
| --- | --- | --- |
| `decimal` | `{"decimal":"102.5"}` | `Decimal` |
| `DateOnly`, `TimeOnly` | `"2026-12-23"`, `"18:30:00"` | text; two days compare with `<` |
| `DateTimeOffset` | `"2026-12-23T18:30:00.000Z"`, or with its offset | text |
| id of a movement | made from its name: the same everywhere | text |
| any other id | `"id-1"`, `"id-2"`..., by order of appearance in the case | text |
| id that the rule created | `{"newId":true}` | any text passes |

Two things are left out: `AthleteId`, and what a class works out from its other properties (`Gain`, `HasScore`). To compare one, give it a name in the result: `new { attempt, gain = attempt.Gain }`.

## When the two disagree

The C# is right, even when it looks wrong: the site is frozen, and athletes will compare the two. Port what it does and report the oddity in an issue. A blocking bug is fixed in both, with the case that shows it.
