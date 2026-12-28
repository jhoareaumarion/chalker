# The readable copy of the Android app

« Fichier lisible », in Profil (#1095): the athlete's data in one JSON file, `chalker-<day>.json`, for reading it elsewhere. **It is not protected**, the app says so before it is made, and the app does not read it back: to restore a logbook, save a « Fichier protégé », which is [the file of a backup](backup-file.md). `app/src/files/readable.ts` makes it.

It is UTF-8, one object. The names inside the lists are those of the types of `app/src/rules/`; days are `2026-12-24`, times of day `18:30:00`, instants ISO 8601 in UTC. Loads and other decimals are numbers.

| Key | Content |
| --- | --- |
| `format`, `version` | `"chalker"` and `1` |
| `exportedAt` | when the file was made |
| `athlete` | the settings: sex, height, default loads, weekly target, timers, sensors |
| `movements` | every movement, of the catalogue (`createdByAthleteId` null) or added; the other lists name them by `id` |
| `sessions` | each session whole: its parts, their sets, lines and quantities, its planned sets, its notes. The last planned set of a movement of a proposed Renfo has `repsInReserve`, 0 to 5 (5 for 5 or more), when the athlete said it. A line in max has `maxUnit`, `reps`, `cal` or `m`. A session changed before its run has `adjustment`, `lighten`, `recover` or `lightenWod` |
| `sessionFeelings` | fatigue (0 to 10) and soreness (0 to 6) rated before a session, null when not given; `id` is that of the session |
| `records` | rep-max records |
| `prAttemptDismissals` | PR attempts put aside |
| `skillAchievements` | skills marked |
| `bodyWeights` | weights typed or received; a received one that was deleted has no value |
| `workouts` | workouts of the watches, with their heart rate |
| `nights` | nights of the watches |
| `watchData` | what the watches sent, as it arrived, in `data` |

## What it does not hold

No token of the sign-in, no recovery key, nothing of a session that is being typed or run, nothing of the copy from the site nor of the passage to the app, nor of where the reading of Polar and Withings is, nor of the classes booked in Peppy, nor of what was deleted (`session_drafts`, `site_copies`, `site_switches`, `brand_readings`, `bookings`, `deletions`). A table that a later migration adds has to be named in `app/tests/files/readable.test.ts`, which fails otherwise.
