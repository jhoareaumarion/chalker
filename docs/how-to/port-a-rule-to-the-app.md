# Port a rule to the app

The app computes everything on the phone, in TypeScript, and the C# of the site is the reference ([ADR 0066](../explanation/adr/0066-local-first-app.md)). Both run the same made-up cases: a C# command writes what the rules receive and what they give, and the tests of the app must find the same.

| | |
| --- | --- |
| `app/src/rules/<subject>.ts` | the ported rule |
| `app/tests/rules/<subject>.test.ts` | its comparison, and the C# tests worth porting |
| `comparison/Chalker.Comparison/Subjects/<Subject>.cs` | the cases, in C# |
| `comparison/cases/<subject>.json` | what the command wrote: never edited by hand |

One subject is one class of `Chalker.Domain`, or a few that go together. It has its own files and there is no list to complete, so several ports can go on at the same time. The example to copy is the 1RM: `OneRepMaxes` and `SetEfforts`.

## Names and files

The C# tells every name, so that a port can call another before reading it.

| In C# | In the app |
| --- | --- |
| a class, record or enum `RepMaxRecord` | the type `RepMaxRecord` |
| a type inside a class, `Kilograms.Problem` | `KilogramsProblem` |
| the values of an enum | texts in camelCase: `"calPerHour"`. `PartType` has the names of the database: `"for_time"`, as `part.type` |
| a method or a getter `Quantity.Parse(text, unit)`, `part.HasScore` | class then member, the object first, the parameters in the same order: `quantityParse(text, unit)`, `sessionPartHasScore(part)`. The class is the one that declares it |
| a constructor or a factory of a catalogue | `newSkillProgress(...)`, `newMovementCatalogue(...)` |
| a constant or a fixed list `Kilograms.Max`, `PartMovement.MaxSets` | `KILOGRAMS_MAX`, `PART_MOVEMENT_MAX_SETS` |
| a tuple that is returned | an object with the names of the tuple |
| a private member | any name, not exported |

A module has the name of the C# file, with dashes: `PrAttempts.cs` is `pr-attempts.ts`. Two cases differ:

- **The shared modules are not completed by a port**, so that no two ports change the same file. They hold the types and what several ports use: `session.ts`, `movement.ts`, `movement-catalogue.ts`, `skill-catalogue.ts`, `benchmark-catalogue.ts`, `place-catalogue.ts`, `rep-max-record.ts`, `lift-estimates.ts`, `pr-attempts.ts`, `benchmark-prescription.ts`, `renfo-planner.ts`, `session-run.ts`. The rest of such a C# file goes in `<name>-rules.ts`: `movement-catalogue-rules.ts`, `renfo-planner-rules.ts`. Only `pr-rules.ts` is completed in place, by the port of `PrRules`.
- **A C# file shared by two issues** gives one module each, named after the method: `session-run-steps.ts` and `session-run-finish.ts` for `SessionRun`.

What has no class in the C# is in `strings.ts` (orders, `trim`, lower case), `days.ts` (days and weeks), `french.ts` (numbers and days as the site writes them) and `local-time.ts`.

## Data

- Everything is `readonly`. Where the C# changes an object, the port gives a changed copy: `{ ...session, rpe }`.
- **A line or a set holds the id of its movement only.** A rule that reads `line.Movement` or `set.Lift` in C# takes `movements: Movements`, the movements by id, right after the session or the part: `line.Movement?.Name` is `movements.get(line.movementId)?.name ?? null`. A movement that is not there is one that the C# has not loaded. The cases leave `Movement` and `Lift` out, and the test passes `movements` of `made-up.ts`.
- A dictionary is a `Readonly<Record<string, T>>`, as in the cases. Read a key that comes from data with `Object.hasOwn`. An object puts keys that look like whole numbers first: when the order counts, make it a list.
- A rule that creates an id takes `newId: () => string` as its last parameter.
- Two objects of C# are equal by reference, two **records** by value; here `===` is always by reference. For lines and parts it is the same as the C#. For records write a comparison, as `prescriptionEquals`; `Distinct()` and `Contains` on records need it too.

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
   - `MadeUp` gives the catalogues of the seed, movements, records, sessions and plans. `MadeUp.Sessions()` has a session of every form, by name: start from it. `MadeUp.Session` and `MadeUp.Plan` make another one from `Renfo`, `Force`, `Amrap`...; they check its parts as the form of the site does, so the form need not be ported first.
   - `MadeUp` is shared by every subject, and no port changes it: what only your subject needs stays in your file.
   - Cover each branch: every type of part, no history at all, each limit and the value on each side of it, results that fall exactly on a half before a rounding, equal values that need the next criterion of a sort, the days before and after midnight.
   - A rule of a page of the site is called too, `internal` included: `PartForm.From(part)`, from `Chalker.Web.Pages.Sessions`. The command starts no server and no database.
   - One that needs a `DbContext` or an `HttpContext` is not called from here: give it unit tests in the app, say so in the pull request, and make no false context.
   - Made-up data only, no real athlete's.
3. **Write the files**: `dotnet run --project comparison/Chalker.Comparison`. Read the result: it is what the site does today. Only your file must change.
4. **Port the rule** in `app/src/rules/`. A module there imports only the others: no React, database, browser or network. The lint and `npm run typecheck` refuse the rest.
5. **Compare**, from `app/`:

   ```ts
   compare("one-rep-maxes", ({ liftId, records, ratios, asOf }: Input) => oneRepMaxesOf(liftId, records, ratios, asOf));
   ```

   `app/tests/comparison/made-up.ts` has the same catalogues, movements and sessions, read from the cases, and builders for the tests you port. It is shared too: no port changes it.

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

## Texts, orders and days

| In C# | In the app |
| --- | --- |
| `StringComparer.Ordinal`, an order of days, times or instants in UTC | `compareText` |
| `StringComparer.CurrentCulture`, an order of names on a screen | `compareFrench` |
| `OrderBy(x => x.Id)` | `compareText`, on ids in lower case; see below for the cases |
| `Trim()`, `IsNullOrWhiteSpace` | `trim(text)`, `trim(text) === ""`: JavaScript has other spaces |
| `ToLowerInvariant()` | `toLowerInvariant(text)` |
| `\d` and `$` in a regular expression | `[0-9]` and `$`. In C#, `\d` takes the digits of every script and `$` a line break at the end: add the case |
| `int.TryParse(text, NumberStyles.None, ...)` | `/^[0-9]+$/`, then at most 2147483647 |
| `day.AddDays(7)`, `day.DayNumber`, `Regularity.MondayOf(day)` | `addDays(day, 7)`, `dayNumber(day)`, `mondayOf(day)` |
| `ToString("0.##", french)` on a decimal | `frenchNumber(value, "0.##")` |
| `ToString("ddd d MMM", french)` on a day | `frenchDay(day, "ddd d MMM")` |

`OrderBy` and `sort` both keep equal values in their order. Two sorts one after the other, `OrderBy` then `ThenBy`, are `compare1(a, b) || compare2(a, b)`. Never sort without a comparison: JavaScript then sorts numbers as texts.

## How a case is written

Properties in camelCase, enums by their C# name (`"fromThreeRepMax"`), a part of a session with its `type` as in the database.

| Value | In the file | In the test |
| --- | --- | --- |
| `decimal` | `{"decimal":"102.5"}` | `Decimal` |
| `DateOnly`, `TimeOnly` | `"2026-12-23"`, `"18:30:00"` | text; two days compare with `<` |
| `DateTimeOffset` | `"2026-12-23T18:30:00.000Z"`, or with its offset | text |
| id of a movement, and any id made by `MadeUp.Id` or `MadeUp.WithId` | made from its name: the same everywhere | text |
| any other id | `"id-1"`, `"id-2"`..., by order of appearance in the case | text |
| id that the rule created | `{"newId":true}` | any text passes |

**A random id is renumbered, so its order is lost.** When a rule sorts by id, give the ids with `MadeUp.WithId`.

Three things are left out: `AthleteId`; what only repeats the object that holds it, or the movement of its id (`SessionId` of a part, `Movement`, `Lift`); and what a class works out from its other properties (`Gain`, `HasScore`). To compare one, give it a name in the result: `new { attempt, gain = attempt.Gain }`.

The cases hold the catalogues of `seed/`: after a change there, write them again (step 3).

## When the two disagree

The C# is right, even when it looks wrong: the site is frozen, and athletes will compare the two. Port what it does and report the oddity in an issue. A blocking bug is fixed in both, with the case that shows it.

Six differences are accepted:

- The site answers with an error page to a load or a quantity typed with digits of another script, or with a line break at its end; the app says that it is not a number.
- For a place that limits the barbell, the site reads a proposed load of 52,5 kg as 525 and leaves the movement out; the app reads 52.5 (#1117). The comparison of the plans leaves out the athletes this happens to, and a test of the app takes their place.
- The estimated fatigue halves a score every 1.5 days on the site and every day in the app (owner, #1267). The comparison gives the estimate the half-life of the site, and tests of the app cover its own ([values](../reference/muscle-fatigue.md#values)).
- What ADR [0073](../explanation/adr/0073-reps-of-a-movement-without-a-load.md) and ADR [0074](../explanation/adr/0074-warm-up-of-unlocked-movements.md) changed in a proposed Renfo is left out with `asSite` in the comparison; tests of the app cover it.
- The load that follows a plan done with several loads leaves out one that was missed in the app, and not on the site (owner, #1350). The cases have one load a session, so both agree on them; tests of the app cover the others ([rule](../reference/renfo-loads.md#loads-follow-what-was-lifted)).
- A proposed PR session starts with a warm-up part in the app only (ADR [0077](../explanation/adr/0077-warm-up-of-a-pr-session.md)). The comparison covers its Force parts, and tests of the app the warm-up.
