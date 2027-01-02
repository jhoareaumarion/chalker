# 0079. In the app, a cardio PR is the best time over a distance or the longest distance over a time, in a table of its own

- Status: accepted by the owner, by merging its pull request; the owner decided the place, the BikeErg and the past sessions on 2027-01-02
- Date: 2027-01-02
- Issues: #1407, epic #1406
- Amends, for the app only: [0063](0063-tabs-for-the-pr-section.md), the name of the section and its tabs; [0045](0045-pr-session-and-pr-offers.md), what becomes a record by itself
- Builds on: [0007](0007-catalogues-and-derived-state.md), [0066](0066-local-first-app.md), [0071](0071-a-max-and-its-unit.md)

## Context

A PR exists only for a lift, at 1, 3 or 5 reps. A time over 2,400 m or the metres of 10 minutes of SkiErg stay in a session, and nothing compares them. The guided entry already counts the SkiErg, the rower and the BikeErg in calories or in metres, a max of metres included (0071); only a distance of 10 km or more is refused, its field stopping at 9,999.

Concept2 ranks a piece only when it matches a distance or a time exactly, in one piece without intervals ([their blog](https://www.concept2.com/blog/concept2s-online-rankingwhat-exactly-is-it)). The rule below is the same.

The site is frozen: what follows is for the app only.

## Decision

### 1. Two kinds, never compared with each other

| Kind | Fixed | Result | The best |
| --- | --- | --- | --- |
| Time | a distance | a time | the lowest time |
| Distance | a time | metres | the most metres |

- Two records are compared only with the same movement, the same kind, and exactly the same distance or time. Nothing is converted or estimated from one to another.
- The PR is worked out from the records, never stored (0007). Of equal results, the earliest is the PR.
- **Movements**: Run, Row erg, Ski erg and Bike erg. The Echo bike and a max of calories are left out.
- **The pace is worked out, never stored**: min/km for the run and the BikeErg, per 500 m for the rower and the SkiErg.

### 2. What can be entered

The form offers the usual values, and a free one:

| Movement | Distances | Times |
| --- | --- | --- |
| Run | 1, 2.4, 5 and 10 km, half marathon | 12 min |
| Row erg, Ski erg | 500 m, 1, 2, 5 and 10 km | 4, 5, 10 and 30 min |
| Bike erg | 1, 4 and 10 km | 4, 5, 10 and 30 min |

- A fixed distance goes from 100 m to 99,999 m, a fixed time from 1 min to 2 h. A result is a time up to 9:59:59, or 1 to 99,999 m. All are whole metres and whole seconds.
- The day is not to come, and the note has 300 characters at most, as for a lift. The treadmill and the damper of an erg go in the note: they do not separate the records.

These lists are conventions: changing one needs no new ADR.

### 3. Found in a session

Saving a done session records the result of a part that holds **one line of one of these movements, one set, and nothing else**:

- a For Time with one distance, finished: its time;
- an AMRAP in max distance (`max_unit` = `m`, 0071): its metres.

Nothing is recorded from a plan, a warm-up, a buy-in, a part with several rounds, blocks or times, a part stopped by its cap, a line with a load, a part with a text beside its line, or a value outside section 2.

- **The best result of the session** for each movement, kind and value becomes a record when it is strictly better than the PR on its date, or the first one. It is linked to the session.
- **Correcting or deleting the session** does as for a lift (0045): a linked record that the session no longer reaches goes, a better one is added, and a deleted session takes its records with it.
- **Sessions done before this version are ignored** (owner, 2027-01-02): none is read, and none is offered in « PR trouvés ». Their results are typed by hand. Correcting one saves it again, so it then counts as any session saved.
- A run or an erg known only from a workout of the watch makes no record.

### 4. Where they show

- In the app, the section « Haltéro » becomes **« Perfs »**, with the tabs **« Haltéro | Cardio | Progrès | Lifts »** (owner, 2027-01-02). « Haltéro » is the board of the lifts, named « PR » until now. In the tab bar, the trophy (`i-trophy`, already in the sprite) replaces the barbell, which only stands for the lifts (owner, 2027-01-02); the barbell stays on what concerns the lifts alone. « Renfo Haltéro » and the addresses do not change.
- A `Changelog:` line still names the page « Haltéro », as the site and the app read the same list; the app shows it as « Perfs ».
- A new cardio PR is said at the end of its session, with those of the lifts.
- Accueil does not change: its line « Force » stays about the lifts. The app sends no notification at 19:00, so there is none to join.

### 5. Storage

A new table, `cardio_records`:

| Column | Type | Rule |
| --- | --- | --- |
| `id` | text | primary key |
| `movement_id` | text | not null, references `movements` |
| `session_id` | text | null when typed by hand; references `sessions`, on delete cascade |
| `kind` | text | `time` or `distance`: what the result is |
| `distance_m` | integer | not null: fixed for `time`, the result for `distance` |
| `time_seconds` | integer | not null: the result for `time`, fixed for `distance` |
| `performed_on` | text | not null, the day |
| `note` | text | null, up to 300 characters |
| `created_at`, `updated_at`, `changed_at` | text | as in `rep_max_records` |

It joins the tables whose changes are followed for the sync, what « tout effacer » deletes, and the exported file. The backup holds the whole database, so it needs nothing more; an older one restores with the table empty.

### 6. Long distances in the guided entry

The field of a distance goes up to 99,999 m, as the database already allows, so that a 10 km or a half marathon can be a For Time. Calories and reps keep their limits. Nothing else of the entry changes: calories stay the first choice of an erg.

## Consequences

- One migration that only adds a table. As with every migration, a phone with the new version cannot give its data back to an older one.
- Any single distance done as a For Time makes a record, a 400 m as well as a 2,400 m. The board can hold distances nobody meant as a test; the athlete deletes them.
- The C# and its comparison cases do not change: these rules are tested in the app alone.
- An interval session written as several parts of 400 m keeps its fastest one, run with the fatigue of the others.

## Alternatives considered

- **Widening `rep_max_records`**: its reps and its load are required, and every rule of the lifts reads them. Each would have to leave the cardio out.
- **Only the usual distances**: a board without stray lines, but a 1,600 m or a 3 km could not be kept.
- **Max calories as a third kind**: on an erg the metres already say who did best, and the Echo bike was not asked for.
- **Past sessions in « PR trouvés »**, as for the lifts: the owner prefers to type the few that matter.
- **Keeping « Haltéro » with a tab « Cardio »**, or a page in Profil: the run would sit under the name of the barbell, or the PRs in two places.
