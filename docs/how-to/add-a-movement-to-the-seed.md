# Add a movement or lift to the seed

The seeded movements are in `seed/movements.json` ([data model](../reference/data-model.md#seedmovementsjson), [ADR 0013](../explanation/adr/0013-one-movement-catalogue.md)). The file is embedded in the build; the `migrate` step inserts every name that is not in the database yet.

## Add an entry

1. Add an object to `movements`. A lift:

   ```json
   {
     "name": "Zercher squat",
     "lift": true,
     "family": "squat",
     "muscles": {
       "principal": ["quads", "glutes"],
       "secondary": ["abs"],
       "support": ["erectors"]
     }
   }
   ```

   A lift also has a `pattern` (`squat`, `hinge`, `clean`, `snatch`, `overhead-press`, `jerk` or `horizontal-press`, plus `contains` and `interferesWith` when they apply): without one, it interferes with no other lift in a PR session ([data model](../reference/data-model.md#seedmovementsjson)).

   Another movement has `"lift": false` and a `group` (`cardio`, `gymnastics` or `weights`) instead of a `family`. A variant of a gesture that already has a family of variants takes its key (`"variantOf": "row"`), so that a proposed Renfo never holds both.
2. Take the muscle levels from the design system's `docs/ui-design/design-system/assets/lifts.json`; add them there first if they are missing.
3. If the entry changes a signed-off list, update the expected names in `tests/Chalker.Domain.Tests/MovementCatalogueTests.cs`, and the alphabetical list in `tests/Chalker.Web.Tests/LiftCatalogueTests.cs` for a lift.
4. Draw its stick figure: pose it in `docs/ui-design/design-system/tools/stick_figures.py` under the name's slug, then run `python3 docs/ui-design/design-system/tools/stick_figures.py` ([rules](../ui-design/design-system/components/figure-pictogram.md)). A test fails until it has one.
5. Run `dotnet test`. A wrong family, group or muscle id, a muscle listed twice, or a name listed twice fails the tests, and would stop the application and `migrate` from starting.

## From a data request

When an athlete adds a movement or a lift, on the site or in the Android app (#1390), Chalker opens an issue labelled `data-request` in the private feedback repository, `jhoareaumarion/chalker-feedbacks` (#418, [ADR 0024](../explanation/adr/0024-bug-reports-as-github-issues.md)). It names no athlete. Its title is `Add movement: <name>`, and its body holds:

- the name, as the athlete typed it, in a fenced `text` block;
- `Lift: yes` or `Lift: no`;
- `Added on (UTC): <yyyy-mm-dd>`.

To handle one:

1. Search `seed/movements.json` for the name, trimmed and case-insensitive. If it is already there, it is a seeded movement or one completed before: close the issue as a duplicate. So is a second request with the same name: each phone has its own catalogue.
2. Otherwise add the entry as above, with the name spelled exactly as in the issue and the same `lift` value. Another spelling would insert a second movement instead of completing the athlete's.
3. Open a pull request whose description has `Closes jhoareaumarion/chalker-feedbacks#<number>` for each request it covers. The issue closes when the pull request merges, and the movement is completed at the next deployment.
4. If the movement should not be added (a typo, a duplicate under another name, a joke), close the issue as not planned with a one-line reason. The movement stays usable as it is; nobody is told.

## What a deployment does with it

- A new name is inserted at the next deployment.
- A name already in the database (compared trimmed and case-insensitive) is not inserted again. Correcting the spelling of a seeded name in the file therefore does not rename it: rename it in the database as the operator.
- A name an athlete added is completed: from the next deployment it takes the entry's family or group, muscles, unit, implements and figure, keeps the name as the athlete typed it and keeps its author ([ADR 0040](../explanation/adr/0040-seed-completes-movements-athletes-added.md)). Give it the same `lift` value as the movement in the database: if they differ, `migrate` leaves the movement as it is and logs a warning, and the operator decides.
- Removing an entry from the file does not remove the movement.
- Families and muscle levels are read from the file at startup and never copied to the database: changing them needs no migration.
