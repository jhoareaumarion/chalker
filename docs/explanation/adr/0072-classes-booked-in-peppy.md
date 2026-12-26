# 0072. In the app, a class booked in Peppy is read from the calendar of the phone, beside the sessions

- Status: accepted by the owner on 2026-12-26
- Date: 2026-12-26
- Issues: #1299, epic #1297; what Peppy writes: #1298
- Amends: [0031](0031-planned-session-reminders.md), for the app only: no reminder before a session prepared for a class
- Builds on: [0032](0032-run-a-planned-session.md), [0034](0034-training-places.md), [0052](0052-one-new-session-button.md), [0056](0056-proposed-sessions-on-the-summary.md), [0064](0064-home-page-in-three-sections.md), [0066](0066-local-first-app.md)

## Context

The owner books the classes of CrossFit MVP in Peppy, and wants them in Chalker, to prepare the session ahead. Peppy can write them in the calendar of the phone. What was seen on 2026-12-26 (#1298, #1299):

- Peppy has its own local calendar, « Peppy ». An event has the name of the class (« Open Gym - Mezzanine »), its start and its end. Nothing names the booking but the number of the event on that phone.
- **A class cancelled in Peppy stays in the calendar, unchanged.** Booked again, it makes a second event beside the first, with another number.
- Only the classes booked on that phone seem to be written.

So the calendar tells what was booked, never what still is. The owner decided to go on, and to say in Chalker when they are not going. They wrote to Peppy about it.

A session has at least one part, and every rule counts on it. A booking has none.

## Decision

### 1. A booking is not a session

A new table, `bookings`, holds one row for each event of Peppy: its number, the name of the class, its day, start and end, and whether the athlete is not going. The sessions do not change, so a booking counts nowhere: neither in a statistic, nor in the muscles, nor in the reminders.

- **A class** is the rows with the same name, start and end: two events of the same class are shown once.
- **« Je n'y vais plus »** marks the rows of the class. It can be undone. A row that comes later, with a new number, is not marked: the class was booked again, and shows again.
- **A row goes when its day is over.** Until then a class with nothing prepared can still be logged.

### 2. A class and its session are linked by their time

Nothing is stored for the link. **A session, planned or done, whose day and time fall within a class is the session of that class**: they are one entry. A class counts from 30 minutes before its start, because a plan that is run takes the time at which it was begun (0032); between two classes that follow each other, the one that has begun wins. So a session already planned at that time is not doubled, a corrected session needs no care, and deleting it shows the class again. A session without a time (00:00) is linked to none.

### 3. Each reading of the calendar

Chalker reads the events of the calendar « Peppy », and of no other, from today on. A phone may have several (seen on 2026-12-26, #1347): all the local calendars whose account or displayed name is « Peppy » are read together, as one. It never writes. It reads when the app opens or comes back to the front, not in the background: with cancellations not written, there is nothing to learn sooner.

| Seen | What happens |
| --- | --- |
| a new number | a new row |
| a known number and name, another time | the class moved: a planned session within the old time moves with it. One that the athlete put at another time is not within it, and stays |
| a known number, another name | another class: the row is replaced |
| a number no longer there | the row goes. A prepared session stays, as an ordinary plan |
| no permission, or no calendar « Peppy » | nothing changes |

The app never deletes a session by itself, and a done session never changes. Should Peppy remove the cancelled events one day, the fourth line follows them with no change here; reading in the background would then be worth looking at again, for the reminder that stays.

### 4. « Je n'y vais plus » on a prepared class

The app asks whether to keep the session or delete it. Kept, it is an ordinary plan at the same time.

**No reminder before a session prepared for a class**: Peppy sends one already (owner, 2026-12-26). The one after it, to log the session, stays: Peppy has none. It still comes for a class that was cancelled in Peppy only.

### 5. Preparing uses « Nouvelle séance »

« Préparer » opens « Quel type de séance ? » and the pages after it, with the day and time of the class: the step that asks for the date is left out, and the summary shows it, where it can be changed. Nothing is made for the classes alone.

### 6. An Open Gym

- **A class is an Open Gym when its name contains « open gym »**, whatever the case. « Séance proposée » then comes first in « Quel type de séance ? ». Another class keeps the usual order, so one that is not recognised loses nothing.
- **The area comes from the name**: « mezzanine » gives `mvp-mezzanine`, otherwise `mvp-floor`. It is chosen beforehand in the Renfo Skill, where it can be changed as today, and whose rule of 0034 does not change. Every class is at CrossFit MVP.
- **On the mezzanine, one general warning: the bar is not dropped** (owner, 2026-12-26). It is above the lifts of the Renfo Haltéro and of the PR session, and at the start of the run. No lift is refused, and nothing is said of the load: the athlete chooses.
- Any session prepared for an Open Gym keeps its area in `sessions.area_key`, which the start of the run reads. The warning shows for every session whose area forbids dropping, a Renfo Skill planned without a class included. Outside the Renfo Skill the area filters nothing.

### 7. Permission, Google Play, backups

- `READ_CALENDAR` is asked when the athlete connects Peppy, after the app has said what it reads. `WRITE_CALENDAR` is never asked.
- The filter on the calendar « Peppy » is in Java: no other event reaches the web part of the app.
- Nothing leaves the phone but in the encrypted backups. Before #1302 is published, the Data safety form of the Play Console is checked against this, and the privacy page says it.
- **Bookings belong to a phone**, since the numbers do: putting a backup or a file in place empties the table, and the next reading fills it. The classes marked « Je n'y vais plus » come back if their events are still there.
- Disconnecting empties the table and keeps the sessions.

## Consequences

- One new table, and no change to `sessions`. An older version of the app cannot open the data, as with every migration.
- A class cancelled in Peppy only stays in « À faire » until its day is over. The screen that connects Peppy says so.
- A class booked on another phone or on the web may never come.
- If Peppy renames its calendar, nothing arrives any more, and nothing is lost: the app says that it finds no calendar.
- No rule ported from the C# changes.

## Alternatives considered

- **Refusing, on the mezzanine, the lifts over 60 kg or whose bar is dropped**, as the Renfo Skill leaves movements out. The owner prefers a warning.
- **A planned session without a part.** Every rule, screen and copy that reads a session would have to accept one with nothing in it, and a cancelled class would sit among the real plans.
- **A stored link between the class and its session.** It has to be kept right after each correction, deletion, restore and new number. The time says the same.
- **Peppy's servers.** They know the cancellations, but have no public access, and Chalker would keep a password.
- **Reading Peppy's notifications.** That permission shows the app every notification of the phone.
- **Asking « Toujours prévu ? » before each class.** One question more for every class, for a few cancellations.
