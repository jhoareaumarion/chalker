# Switching from the site to the app

What the server and the Android app say to each other when an athlete leaves the site for the app (#1139, ADR [0066](../explanation/adr/0066-local-first-app.md) section 5). The addresses, their token and their errors follow the rules of the [configuration reference](configuration.md#application-port-8080-for-the-android-app). The code is `AppSwitch.cs` and `AppSwitchRequests.cs`.

## Where the logbook is: `GET /api/v1/me`

```json
{
  "athlete": { "id": "<uuid>", "displayName": "<name>" },
  "oldestAppVersion": "0.0.0",
  "site": {
    "state": "open",
    "switchedAt": null,
    "switchedWith": null,
    "deletionFrom": "2027-02-11",
    "deletedAt": null,
    "undone": null,
    "connectedApps": ["polar"]
  }
}
```

| `state` | Meaning |
| --- | --- |
| `open` | the logbook is on the site. The athlete may copy it and switch |
| `switched` | the app is the logbook. The site shows what it has, read only, until the deletion |
| `deleted` | the same, and the site has nothing left |
| `none` | the app is the logbook since the first day: the site never had one |

| Property | Value |
| --- | --- |
| `switchedAt` | an instant in UTC, for `switched` and `deleted`; else `null` |
| `switchedWith` | the identifier of the backup that the switch named, for `switched` and `deleted`; else `null`. Another one than that of this phone: the switch was made on another phone |
| `deletionFrom` | a day. `open`: what a switch made now would give, to show before asking; it moves at midnight in the athlete's zone. `switched`: the day fixed by the switch, « à partir du ». Else `null` |
| `deletedAt` | an instant in UTC, for `deleted`; else `null` |
| `undone` | `{ "at", "switchedAt" }`, the last switch that the operator undid, two instants; `null` if there is none. It stays after another switch |
| `connectedApps` | the apps connected to the site, among `withings`, `polar` and `garmin`. Still said after a switch, until the deletion |

A property without a value is `null`, never absent. Whether a backup was received since the switch is read in `GET /api/v1/backups`: a `receivedAt` after `switchedAt`.

## The copy: `GET /api/v1/export`

The export has `copy`, an opaque text of a few hundred characters. The app keeps it with the logbook it puts in place, and gives it back as it is. It names the athlete, the state of their logbook and the time, all from the instant of the export.

## The switch: `POST /api/v1/switch`

Exists only with `Chalker__Backups__Path`, like the backups.

```json
{ "copy": "<the text of the export>", "backup": "<the id that POST /api/v1/backups gave>" }
```

The backup is one that this phone made after the copy. The app names it because another phone, with an older logbook, may send one in the meantime.

**Before asking**, the app keeps both values: when the answer is lost, it sends the same request again.

200: the object `site` of `/me`, `{"site":{...}}`, with `state` `switched`. The same `backup` sent again gets the same answer with the same dates, even when that backup is not there any more.

| Status | Code | Meaning | What the app does |
| --- | --- | --- | --- |
| 409 | `site_changed` | the athlete changed something on the site after the copy, or the copy is of another account, or it cannot be read | copy again |
| 409 | `backup_needed` | no backup of this athlete has this identifier, or it was received before the copy. Also when another phone sent one since on the same day: one backup of a day is kept | make a backup, ask again with it |
| 409 | `already_switched` | the switch was made with another backup, so on another phone; or the state is `deleted` or `none` | ask `/me` again: the logbook is already in the app |
| 400 | `bad_request` | the body is not the one above | |
| 503 | `unavailable` | the database or the volume of the backups cannot be reached; nothing changed | try again later |

They are looked at in this order: `already_switched`, `site_changed`, `backup_needed`. As everywhere under `/api/v1`, 401 and 403 come first; 403 `unknown_athlete` also when the account was reset meanwhile. A body over 8 KiB is 413 `too_large`.

The request holds the row of the athlete first, as every change of the site, the reset, the undo and the backups do. So a change on its way is counted before the copy is compared, and one that comes after is refused.

**What counts as a change** is what the athlete does themselves on the site: a session, a record, a skill, a weight, a setting, a movement added, an app connected. The nights, workouts and weigh-ins that the site receives do not count, nor does closing a message. An undone switch counts as a change: a copy made before it is of no use any more.

## A new member: `POST /api/v1/athlete`

It reads nothing of what is sent: a small body, such as the `{}` that the app sends with every request, is ignored. One over 8 KiB is refused, as by the relay (413 `too_large`). Creates the athlete of a member of the organization who has none, with the state `none`. 200, with the body of `GET /api/v1/me`. For someone who is already an athlete it changes nothing and answers the same.

The app calls it once, right after a sign-in that the athlete asked for to start a new logbook, when `/me` answers 403 `unknown_athlete`. Never for « Reprendre mon carnet du site », nor from work in the background: an account that was reset on the site would come back by itself, without a logbook there. Every other address keeps answering 403 `unknown_athlete`.

## After the switch

The backups, the relay for Polar and Withings, `/me`, the bug report and the export (until the deletion) answer as before, whatever the state. So they do for an athlete whose site is read only by an agreed date.

## The site is read only

From the switch on, and from the day agreed with the operator (`read_only_from`, midnight in the athlete's zone), the site refuses the changes. `SiteRules` alone decides, and it is asked twice:

| Where | What it does |
| --- | --- |
| The gate, in front of the pages (`ReadOnlySite.cs`) | Refuses every request that is not a reading, unless the page says otherwise. Answers 422 with the header `Chalker-Read-Only: 1` and a page that says why; the scripts then leave the form as it was typed, and the outbox keeps the entry. Closes the pages of forms, which lead home |
| The save (`ChalkerDbContext.SaveChangesAsync`) | Holds the athlete's row, reads it, and refuses: a switch made since the request came in is seen |

| On the page | Read only by date | Switched |
| --- | --- | --- |
| nothing: what is sent to it changes the logbook | refused | refused |
| `[Changes]`: a page of a form, closed too | refused | refused |
| `[Changes(SiteChange.OwnData)]`: the reset, the disconnection of an app | allowed | refused |
| `[AlwaysOpen]`: signing out, the errors, the privacy page, « À envoyer » | allowed | allowed |

**The addresses under `/api/v1` are not behind the gate**: they have a pipeline of their own, and none changes the logbook of the site. One that would is refused by the save, by default: 409 `site_read_only`. A test lists every address that is not a reading (`ReadOnlySiteTests`): add a new one there, with what it changes.

Once the site has deleted the logbook (`deleted`), or never had one (`none`), every page leads to `/in-the-app`, which says so.

## The deletion

`switch delete` ([how](../how-to/switch-an-athlete-to-the-app.md#delete-what-the-site-has)), run by the operator, never by itself (#1141). The code is `LogbookDeletion.cs`. One transaction, which holds the row of the athlete first, like the save, the reset, the switch, the undo and the backups: each of them comes before, or finds the logbook deleted.

1. The checks: `switched`; `deletion_from` has come in the athlete's zone; a backup that arrived after the switch, and after the one it named, is on the volume, and its bytes still give its SHA-256.
2. The rows go (`AthleteRows.cs`, shared with the reset), and the row of the athlete is blanked but for what [the data model](data-model.md#athletes) says.
3. The rows are counted again, in every table that refers to an athlete by the model of the database: one row left, and everything goes back.
4. The user in Open Wearables is deleted.
5. The commit.

| What fails | What it leaves | The same command again |
| --- | --- | --- |
| before 4, or Open Wearables in 4 | everything, unless Open Wearables deleted without its answer coming back: then as below | starts over |
| the commit | everything on the site, but no user in Open Wearables | finishes: a user that is not there any more counts as deleted |

A work that was already under way (nights, workouts, weigh-ins) cannot bring rows back: it saves with the athlete's row held, and stops for them once `site_deleted_at` is set or the row is gone. Holding the row does not count as a change: `site_revision` does not move.

## On the phone

The code is `app/src/switch/`; its page is `/switch` (`app/src/screens/switch/`). Three doors lead to it: « Reprendre mon carnet du site » of the first opening and of a lost key, the row « Passer du site à l'appli » of Profil, and a notice on Accueil, only for a logbook that came from the site, which « Plus tard » hides for 14 days.

The passage is the row of `site_switches`, in the logbook itself: a copy, and then a backup, holds how far it had gone. There is one row at most.

| Step | Done when |
| --- | --- |
| the copy | the logbook of the site is in place, or the one of the phone is kept, and the row holds `copy`. Both are one transaction |
| the key | the backups are on |
| the backup | the last one received holds the logbook as it is now (`mark` in the state of the backups). A new entry makes it old |
| the request | `asked_at` and the backup are written before it leaves, only if nothing was noted since that backup |
| the end | `switched_at` is written. The next backup carries it |

- On a first opening (`first`), the copy is no logbook until the end: the app opens on the first choice and `/switch`, and nothing is noted in it. « Commencer un nouveau carnet » erases it, only while `/me` says `open`.
- With two logbooks that both have new entries, the athlete chooses one. What stays out is listed in `left_out`, to be known at the next copy. The nights, workouts and weigh-ins of the site are added to the logbook of the phone; one that was deleted here stays deleted.
- An answer that is lost changes nothing here: the app asks `/me`, at once, at each opening and on each return, and sends the same request again if the site is still `open`.
- The backup after the switch leaves by itself, also when the app is left or swiped away. When Android kills the app in the second after the answer, before `switched_at` is written, that backup waits for the next opening, which asks `/me` first. Meanwhile nothing can be noted, and the homelab has the backup that the switch named, with the whole logbook. A phone lost before that opening is restored from it: nothing is missing, but the row of the unfinished passage is not restored, so that Profil does not say that the site was left. The deletion on the site therefore waits for a backup received since the switch.
- A switch is this phone's when `switchedWith` is a backup that it has asked with, also before a newer copy. Those are kept outside the logbook, so that a backup restored elsewhere does not bring them. Any other one was made on another phone: this one keeps what it has.
- Once `/me` has an `undone` of that same `switchedAt`, Accueil lists what was noted or corrected here since the copy that the site knows.
- « Activer les sauvegardes » of a logbook that never came from the site asks `/me` once signed in, then `POST /api/v1/athlete` on 403 `unknown_athlete`. When that fails, no key is shown: the backups would be refused.
