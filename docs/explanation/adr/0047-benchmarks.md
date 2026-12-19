# 0047. A benchmark is a seeded WOD in three versions; an attempt is a part marked with one, compared within its version

- Status: accepted by the owner on 2026-12-17; amended by [0052](0052-one-new-session-button.md) on 2026-12-18 (« Nouvelle séance » asks the kind of session, then Benchmark or Libre, instead of « Benchmark » or « Personnalisée »); the athlete's choice is a plain profile field, « Sexe », since #707 (see below); amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (capped attempts compare by reps missing, AMRAPs scored in reps by total reps)
- Date: 2026-12-17
- Issues: #599, for #600, #601, #602, #9 and #604 (epic #598)
- Amends: [0006](0006-session-parts-in-one-table.md) and [0009](0009-french-only-ui-and-fixed-locale.md), where they withdraw Rx and Scaled (#39): for benchmarks only; in 0006, "nothing may refer to a part by its identifier" stays true, and a part is marked by its position in a session
- Builds on: [0007](0007-catalogues-and-derived-state.md) (a catalogue in a seed file, states derived), [0015](0015-structured-movement-lines.md) and [0019](0019-sets-on-movement-lines.md) (movement lines and their sets), [0029](0029-planned-sessions-and-proposed-renfo.md) (a choice before the form, a form filled from the query string), [0041](0041-whiteboard-photo-reading.md) (the « Nouvelle séance » action sheet)

## Context

An athlete wants to do a well-known WOD again (Fran, Grace...) and see whether they progressed (#598). Until now a workout has no identity: "Refaire un autre jour" (#402) copies a session, which the athlete can then change freely, so two results of "the same" WOD may not be comparable at all. The owner decided on 2026-12-17 that a workout of this kind gets an identity of its own, a benchmark, and answered the questions of #601, #602 and #9 the same day.

The basis gathered with the owner in #598:

- **Only an identical prescription compares.** Same movements, reps, loads, standards and format (AMRAP duration, For Time cap, EMOM intervals). Rx is compared with Rx only, Scaled with Scaled.
- **Formats differ.** An AMRAP scores rounds and reps. A For Time finished under the cap and one stopped by the cap (reps at the cap) are not on the same scale.
- **Day-to-day variability is real.** In the only test-retest study found of a CrossFit-style benchmark, Fight Gone Bad done three times 10 days apart by 21 trained athletes, the total score had an ICC of 0.90 and a standard error of measurement (SEM) of 17.3 reps, 6 % (Durkalec-Michalski et al., *Sci Rep* 2021, 11:7263, doi:10.1038/s41598-021-86660-x). The minimal detectable change was 34.3 reps, about 12 %. The mean rose from 270 to 291 reps over the three trials (not significant): repeats improve partly through pacing and familiarity, before fitness changes.
- **One movement inside a mixed WOD is not compared.** Cross-fatigue and pacing make it meaningless. Per-movement progress is the PR board and the estimated 1RM ([0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md)).

Chalker withdrew Rx and Scaled on 2026-12-06 (#39). On 2026-12-17 the owner partly reversed this, for benchmarks only: each benchmark has an Rx, a Scaled and a Beginner version, and results compare within one version. Ordinary parts still have no level.

## Decision

### A benchmark is a seeded, shared WOD in three versions

- A benchmark has a **key** (a permanent slug, `fran`), a **name** ("Fran", not translated), a **part type** (`amrap`, `for_time` or `emom`) and **three versions**, `rx`, `scaled` and `beginner`. Each version is a fixed prescription in the fields of the session form: the type's parameters (AMRAP duration; For Time cap; EMOM interval and count), `times` = 1, and the movement lines with their sets, reps and quantities (ADR 0015, 0019). What those fields cannot hold (a wall-ball target height, a movement standard) is the version's text, which fills the part's description.
- A load is prescribed for women and for men, as on a board. The athlete's choice says which one applies (below).

### The athlete chooses « Homme » or « Femme » for the prescribed loads

Decided by the owner on 2026-12-17. Amended on 2026-12-18 (#706, #707): it is a field about the athlete, « Sexe », which the benchmarks use; see the amendment at the end of this section.

- `athletes` gains **`benchmark_loads`** (text, null; `women` or `men`), a profile setting like `bar_kg`. It is set with a segmented button bar « Homme / Femme », in the onboarding (ADR 0044) and in Profil, under a line saying it is used for the benchmark prescriptions. It is used for nothing else. *(Renamed `sex` by the amendment below.)*
- **Filling the form.** When a version is opened in the form, each load of a line takes the column of the setting. The athlete can still change it, as any field.
- **« Modifié ».** A load is compared with the version's load in the column of the athlete's setting at the time of the view; the other column counts as a difference. It is derived like the rest (below), so changing the setting re-evaluates past attempts.
- What happens while the setting is null (the athlete skipped it) is the product owner's decision, in the story of the setting (#624): which load fills the form and which one « modifié » compares with, or whether starting a benchmark asks for it first. The design above holds for any of these.
- **Amendment of 2026-12-18 (#706, #707): « Sexe ».** The owner decided that the field is a fact about the athlete, not a setting of the benchmarks; that the benchmark loads use it is secondary. It is called « Sexe » wherever it is asked, with the choices « Homme » and « Femme » (stored `men` and `women`, as before). The column is **`athletes.sex`** (text, null, check `sex in ('women', 'men')`) and the code says `Sex`; `BenchmarkLoad` keeps its name, since it is a load. It is asked in a **dedicated first step of the onboarding**, « Ton profil » (`/start/profile`), where the choice is required and checked by the server; it replaces the skippable question that ended the step of the maxes. An athlete who has no choice (an account older than the step, or one who left the onboarding by the navigation) is still asked on the version step of a benchmark, and can choose in Profil. In Profil a choice is saved as soon as it is made, with no « Enregistrer »: saving there needs JavaScript (owner, 2026-12-18). Migration, under ADR 0003 (expand, then contract): the migration adds `sex` with its check and copies `benchmark_loads` into it; the code reads and writes only `sex`; `benchmark_loads` stays, unused, so that the previous release keeps working. #710 removes it in two more releases, because the model of #707 still selected the column: the first stops mapping it, the second copies into `sex` a choice saved only in `benchmark_loads` during the rollout (a choice in `sex` wins), then drops the column and its check.
- The **catalogue is a seed file**, `seed/benchmarks.json`, loaded at startup into an immutable `BenchmarkCatalogue` in `Chalker.Domain`, as the skill tree is (ADR 0007). No table. Movements are named as in `seed/movements.json`. A rep scheme such as 21-15-9 is one line per movement with one set per round, the convention of the photo reading (#427): Fran is a Thruster line of sets 21, 15, 9 and a Pull-up line of sets 21, 15, 9. "5 rounds of" is one set per round on each line.
- A validator in the domain checks the file: unique keys and names, the three versions, a scored type, known movements, units a movement accepts, at most 15 lines (ADR 0019). A unit test runs it on the committed file; the application and `migrate` refuse to start on a bad file.
- **Keys are permanent.** A benchmark removed from the file leaves its attempts stored, shown as ordinary parts. A version's prescription is not changed once shipped, except to correct an error (which may change which past attempts are « modifié », see below); a different workout is a new benchmark.
- Every athlete sees the same catalogue. The athlete's own benchmarks are out of scope (open question of #598); if they come, the catalogue moves to a table with one migration, as ADR 0007 foresaw for skills.

### An attempt is a part marked with a benchmark version

- `session_parts` gains **`benchmark_key`** (text, null) and **`benchmark_version`** (text, null; `rx`, `scaled` or `beginner`). Both null or both set, only on `amrap`, `for_time` and `emom` (check constraint). The part's type must be the benchmark's: an application rule, since the catalogue is not in the database. An index on `(athlete_id, benchmark_key)` serves the history.
- **An attempt is a done part so marked.** Its result is the part's score, on the session's date. A part with a score is never planned (ADR 0029), so every attempt is done.
- **Started from the catalogue (#601).** « Nouvelle séance », and « Faire une séance » on the home page (#604), first ask « Benchmark » or « Personnalisée », beside the photo rows of the action sheet (ADR 0041). Without the script, or without photo reading, « Nouvelle séance » leads to the same choice as a page instead of the empty form. « Personnalisée » leads to the form as today. « Benchmark » leads to the catalogue, then the version, then the ordinary session form, reached by an address with `benchmark=<key>&version=<version>`: the form is filled from the catalogue as a proposed Renfo is filled from its query string (ADR 0029). Nothing is stored until the session is saved. The session can hold other parts.
- **The mark travels with the part.** The form carries the two values of each part as hidden fields, so that replacing the parts on save (ADR 0006) and the offline form and outbox (ADR 0025) keep them. Changing a marked part's type in the form drops its mark. Changing anything else keeps it.
- **Marked afterwards (#602).** On a done session's page, an AMRAP, For Time or EMOM part can be marked with a version of a benchmark of the same type, or unmarked. The post names the session, the part's position and the session's `Version` (ADR 0025), and sets or clears the two columns. Parts keep no identity across edits (ADR 0006); the position and the version token are enough, as for any change to a session.
- The part has **no name column**. "Fran · Rx" is drawn from the catalogue by key and version.
- **Deleting the session deletes its parts**, and with them the attempt. The comparisons are derived, so the other attempts' previous and best follow at the next view.

### A modified attempt: derived, highlighted, still compared

- An attempt is **« modifié »** when its prescription differs from its version's. The difference is computed in the domain on each view (`BenchmarkPrescription.Differences(part, version)`), never stored, like a PR (ADR 0007). It compares what the version prescribes: the type's parameters, `times`, and line by line the movement, the number of sets, and each set's reps and quantities. A quantity the version leaves out (a box height on Box pike push-up) is not compared. The description is not compared.
- The list of differences serves both purposes: the « modifié » mark wherever the attempt appears (its card in the sessions list, the comparison, « Précédents résultats »), and on the part's page, each changed field highlighted against the version's value.
- **A modified attempt stays in the comparison** (owner, 2026-12-17): it can be the previous attempt or the best, with a difference figure like any other, and carries its mark there.

### Comparison within one version, derived on each view

`BenchmarkComparison` in `Chalker.Domain` is a pure function of the athlete's attempts of one benchmark version (ADR 0005: only their own). For an attempt, as of its date (ADR 0020, rule 1: a later attempt does not change what an earlier one shows):

- **Previous**: the latest attempt of the same version before it, by session date, then session time, then part position.
- **Best**: the best attempt of the same version up to and including it; on equal results, the earliest. It is a **new best** when it is strictly better than every earlier attempt and there is at least one. A first attempt of a version says so, with nothing to compare.
- **Better, equal or worse**, by type:
  - AMRAP: more rounds, then more extra reps.
  - For Time: any time finished under the cap beats any capped result. Between two finished, the shorter time. Between two capped, more reps at the cap.
  - EMOM: the higher result (`total_reps`).
- **Difference**, this attempt against the previous and against the best, in the part's unit and in % of the other attempt's figure:
  - For Time, both finished: seconds. Both capped: reps at the cap. One finished and one capped: **no figure**; it only says which one was capped.
  - AMRAP: total reps, `rounds × reps of one round + extra reps`. The reps of one round are the sum of the attempt's own lines counted as `PartMovement.Count` counts them (#520, #521), so a modified round counts as it was done. The order stays rounds then reps.
  - EMOM: `total_reps`.
- **Normal variation**: a difference under **6 %** of the other figure is within normal variation (the SEM of Fight Gone Bad, decided by the owner on 2026-12-17). One constant in the domain. Under the SEM a difference is surely noise; above it, it may still be noise up to about 12 % (the MDC above). The owner chose the SEM.
- **« Précédents résultats »** lists the athlete's sessions holding an attempt of that benchmark, every version, newest first, laid out like the sessions list, each with its version and its « modifié » mark.

### The catalogue to seed

Sources: the pages `https://www.crossfit.com/benchmark/<name>`, read on 2026-12-17, which give the Rx version and, for most, an "Intermediate" and a "Beginner" version. Chalker's **Scaled is that Intermediate**. Where the page gives only Rx, or an Intermediate identical to Rx, Chalker's own Scaled and Beginner are marked **Chalker**: they follow the patterns the pages use for similar workouts (lighter bar a step down the Grace ladder, the next easier movement of the skill tree, Diane's 15-12-9 for Beginner). Only the workouts' names and prescriptions are used; nothing in Chalker is presented as a CrossFit product.

Conventions of the table:

- **Loads are men/women.** The pages give pounds only. Chalker converts: pounds × 0.4536 rounded to the nearest kilogram (95/65 lb is 43/29 kg, 135/95 lb is 61/43 kg, 225/155 lb is 102/70 kg, the usual metric equivalents), except 45 and 35 lb, the bars, which are 20 and 15 kg. Kettlebells land on their usual sizes (53/35 lb is 24/16 kg).
- **Distances**: 1 mile is 1600 m.
- **Caps are Chalker's.** No page sets a cap. Where a page says the workout "should not exceed" a time to keep its stimulus, the cap is that time; otherwise it is Chalker's estimate (marked *). One cap per benchmark, for its three versions. The owner confirmed the caps of the table on 2026-12-17.
- Every version is written out in full, even where it repeats Rx.

| Benchmark | Type | Rx | Scaled | Beginner |
| --- | --- | --- | --- | --- |
| **Fran** | For Time, cap 12 | 21-15-9 Thruster 43/29 kg, Pull-up | 21-15-9 Thruster 34/25 kg; 12-9-6 Pull-up | 21-15-9 Thruster 20/15 kg, Ring row |
| **Grace** | For Time, cap 8 | 30 Clean and jerk 61/43 kg | 30 Clean and jerk 52/34 kg | 30 Clean and jerk 34/25 kg |
| **Isabel** | For Time, cap 10* | 30 Snatch 61/43 kg | Chalker: 30 Snatch 43/29 kg | Chalker: 30 Snatch 29/20 kg |
| **Diane** | For Time, cap 15 | 21-15-9 Deadlift 102/70 kg, Handstand push-up | 21-15-9 Deadlift 84/57 kg, Box pike push-up | 15-12-9 Deadlift 52/34 kg, Pike push-up |
| **Elizabeth** | For Time, cap 15* | 21-15-9 Clean 61/43 kg, Ring dip | Chalker: 21-15-9 Clean 52/34 kg, Bar dip | Chalker: 15-12-9 Clean 34/25 kg, Box dip |
| **Jackie** | For Time, cap 22 | Row erg 1000 m, 50 Thruster 20/15 kg, 30 Pull-up | Row erg 1000 m, 50 Thruster 15/11 kg, 30 Pull-up | Row erg 800 m, 30 Thruster 11/7 kg, 20 Ring row |
| **Karen** | For Time, cap 15* | 150 Wall ball 9/6 kg (target 3 m / 2.7 m) | 150 Wall ball 6/5 kg (same targets) | 75 Wall ball 5/3 kg |
| **Helen** | For Time, cap 15 | 3 rounds: Run 400 m, 21 American kettlebell swing 24/16 kg, 12 Pull-up | Chalker: 3 rounds: Run 400 m, 21 American kettlebell swing 16/12 kg, 12 Jumping pull-up | 3 rounds: Run 200 m, 15 American kettlebell swing 12/8 kg, 9 Jumping pull-up |
| **Nancy** | For Time, cap 20* | 5 rounds: Run 400 m, 15 Overhead squat 43/29 kg | 5 rounds: Run 400 m, 15 Overhead squat 29/20 kg | 5 rounds: Run 200 m, 10 Overhead squat 20/15 kg |
| **Annie** | For Time, cap 12 | 50-40-30-20-10 Double under, Sit-up | 30-25-20-15-10 Double under, Sit-up | 35-25-15-10-5 Single under, Sit-up |
| **Cindy** | AMRAP 20 min | 5 Pull-up, 10 Push-up, 15 Air squat | Chalker: 5 Ring row, 10 Knee push-up, 15 Air squat (AMRAP 20) | AMRAP 12: 3 Ring row, 6 Knee push-up, 9 Air squat |
| **Chelsea** | EMOM 30 × 1 min | 5 Pull-up, 10 Push-up, 15 Air squat | Chalker: EMOM 30: 3 Pull-up, 6 Push-up, 9 Air squat | Chalker: EMOM 20: 3 Ring row, 6 Knee push-up, 9 Air squat |
| **DT** (Hero) | For Time, cap 20* | 5 rounds: 12 Deadlift, 9 Hang power clean, 6 Push jerk, 70/48 kg | Chalker: the same at 52/34 kg | Chalker: the same at 34/25 kg |
| **Murph** (Hero) | For Time, cap 60* | Run 1600 m, 100 Pull-up, 200 Push-up, 300 Air squat, Run 1600 m; vest 9/6 kg if available, in the text only (see below) | Run 1600 m, 50 Pull-up, 100 Push-up, 150 Air squat, Run 1600 m | Run 800 m; 10 rounds: 5 Ring row, 10 Knee push-up, 15 Air squat; Run 800 m |

Notes on the sources:

- Fran's cap: "should not exceed 10-12 minutes"; Grace "7-8 minutes"; Helen "within 15 minutes"; Diane "12-15 minutes"; Jackie "roughly 22 minutes"; Annie "should not exceed 12 minutes". Nancy's page gives an average of 15 to 18 minutes; Murph's 36 to 46 minutes for Rx.
- Cindy's and Helen's Intermediate on the page is "same as Rx'd" (Cindy: reduce reps if the range of motion suffers), so Chalker writes its own Scaled; their Beginner is the page's. Cindy's Beginner "assisted push-ups" is Knee push-up, Murph's "push-ups from the knees or with hands on a box" too.
- Elizabeth, Isabel, Chelsea and DT pages give Rx only. Chelsea is scored by rounds completed; in Chalker an EMOM's result is its total reps (#520), which orders the attempts the same way.
- **Murph's vest** (owner, 2026-12-17). The page says to wear a 20/14 lb (9/6 kg) vest "if you have one". In this milestone Rx has no vest in its fields; the vest is in Rx's text, and a vest worn or not never makes an attempt « modifié ».
- Rx movements use the generic catalogue entry the page names (Clean, Snatch, Handstand push-up, Pull-up), so a squat or power variant, kipping or strict, is the athlete's; a different catalogue movement makes the attempt « modifié ».

Left out of this milestone: Barbara (rests between rounds, each round scored), Linda (loads in fractions of bodyweight), Lynne and Nicole (scored by max reps of one movement), Gwen (scored by load), and Mary, Angie, Kelly, JT, Nate and Randy (they fit the formats but have only an Rx version on their pages). The owner accepted on 2026-12-17 Chalker's own Scaled and Beginner versions above (Isabel, Elizabeth, Chelsea, DT; Scaled for Cindy and Helen) and these exclusions for now: a later milestone adds the excluded benchmarks and the scoring methods they need.

### Movements missing from `seed/movements.json`

- **Sit-up** (the AbMat sit-up of Annie; the seed has GHD sit-up only).
- **Jumping pull-up** (Helen Scaled and Beginner).

Everything else in the table is in the seed. #601 adds the two with their muscles, group and implements, and the French aliases (« abdos », « sit-up », « traction sautée »).

## Alternatives considered

- **Repeat a session ("Refaire un autre jour", #402).** It stays, but a copy has no identity and is silently editable: comparing copies compares workouts that may differ.
- **Benchmarks in a table, seeded by `migrate`.** Needed only for the athlete's own benchmarks, which are out of scope. The file is reviewed by pull request and checked by a test, as the skill tree.
- **A separate table of attempts pointing at a part.** Parts are replaced on every save (ADR 0006); a foreign key to a part would be broken by each edit. Two columns on the part travel with it.
- **Storing the « modifié » flag or the comparison.** Each edit, deletion or backdated attempt would need repair; deriving costs nothing at tens of attempts.
- **Leaving modified attempts out of the comparison.** Rejected by the owner on 2026-12-17: they stay, told apart at a glance.
- **Choosing the women's or men's load at each attempt**, stored as a third column on the part. One choice in the profile is simpler, and the owner chose it.
- **A level on every part (#39 in full).** The owner reversed it for benchmarks only.

## Consequences

- Migration: two nullable columns, a check constraint and an index on `session_parts`; existing parts are unmarked. A rollback to the previous release ignores the columns (no data lost).
- `docs/reference/data-model.md` gains the columns (and `athletes.benchmark_loads` with its story) and the seed file's format with #601.
- At acceptance, the status lines of 0006 and 0009 point here for Rx, Scaled and Beginner on benchmarks.
- Correcting a version in the seed can change which past attempts show « modifié ». A different workout is a new key.
- Migration: one nullable column, `athletes.benchmark_loads` (renamed in two releases to `athletes.sex`, see the amendment); existing athletes have no choice until they make one in Profil.
- **Later milestones** (owner, 2026-12-17, no design here): a load on the movements concerned, for Murph's vest; the benchmarks left out above, with the scoring methods they need (rounds scored separately, loads relative to bodyweight, max reps, max load).
- The comparison is only as good as what the athlete enters: a For Time saved without its cap, or a load not changed in the form, is compared as entered.
- The catalogue is tested by the validator and a test on the committed file (counts, keys, every movement known). The comparison and the differences are domain tests per type and per edge case: first attempt, equal results, finished against capped, modified as previous and as best.
