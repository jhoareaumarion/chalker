# Add a screen or a page to the app

One file adds it, and no list has to be changed, so several screens can be written at the same time. `app/src/App.tsx` draws the tabs and the page around it.

```tsx
// app/src/screens/profile/time-zone.page.tsx: any folder, the name ends in .page.tsx
import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { reader } from "../../texts/texts";
import timeZoneFr from "../../texts/timeZone.fr.json";

const texts = reader(timeZoneFr); // the texts of the page, in a file of its own

function TimeZone() {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Title")} />
    </div>
  );
}

export default page("/profile/time-zone", TimeZone);
```

- **The screen of a tab** is already there: replace the content of `home`, `sessions`, `prs`, `skills` or `profile.page.tsx`. Accueil keeps `<UpdateNotice />` under its title.
- **An address with a part that changes**: `page("/sessions/:id", Session)`, where `Session` receives `{ id }`, a text.
- **Without the tabs**, for a step to finish before anything else, as the first arrival: `page("/start", Start, { alone: true })`.
- **To open it**: a link, `href="#/sessions/12"`, in any component; or `open("/sessions/12")` of `navigation.ts` after an action. A link to a page that no file has yet opens « Rien à afficher », so two pages can be written in any order.
- **The title is an `<h1>`**: it takes the focus when the page opens, or a moment later when it comes with the data.
- **The page underneath stays as it was**, with its fields and its scroll position. In a browser test, look inside `page.getByRole("main")`, which is the page on screen.
- **A page without the tabs**, a step to finish or to leave before anything else: `page("/import", Import, { alone: true })`. `restart("/", "/profile")` of `navigation.ts` leaves every open page for others.
- **Without a logbook, the app opens on `/start`** (`app/src/logbook.ts`): there is one once the row of `athletes` is written. A browser test has one unless it gives a database of its own.
- **Nothing goes under the clock**: the app is drawn behind the bars of Android. What sticks to the top of the screen starts at `env(safe-area-inset-top)`; `app.css` does it for the bars of the design system.

## Read the data

As on the site, a page has three pieces: a **reader** (the queries, then the rules: the `PageModel`), `useData`, and components that show what they are given.

```tsx
import { useToday } from "../../clock";
import { allMovements, allRecords } from "../../data/shared";
import { useData } from "../../data/useData";

async function readLift(data: Database, id: string, today: Day) {
  const lift = (await allMovements(data)).get(id);
  if (!lift) return null; // the page says that it does not exist
  const plans = await data.all(sessions, "is_planned = 1 and performed_on >= ?", today);
  return liftPageOf(lift, await allRecords(data), plans); // a rule of src/rules
}

function Lift({ id }: { id: string }) {
  const lift = useData(readLift, id, useToday());
  if (lift === undefined) return null; // the first reading, a moment
  ...
}
```

- **It reads again by itself** when anything is written, when the whole database is replaced, and when a parameter changes. The former answer stays on screen meanwhile, so an answer holds what it is about (the month, the filter). A page under another one reads nothing, and looks for a change when back returns to it.
- **The reader is outside the component**, and its answer depends on the data and its parameters alone: texts, numbers, booleans, null, or lists of them. Give it the day, `useToday()`, which moves at midnight.
- **It may call the database several times**: a write between two calls ends in a new reading, and the mix is never shown.
- **What several pages take** is in `src/data/shared.ts` (movements, athlete, records, skills reached), read once until something changes. The catalogues of `seed/` are in `src/catalogues.ts`. The time zone and the time are in `src/clock.ts`.
- **A list over all the years takes a light query**, one row a session with what it shows, not whole sessions: `data.all` also takes a kind that is only read. Everything is read one after the other.
- **An error** of the reader or of the page takes the place of that page alone, with « Réessayer ».

### On made-up data

`app/tests/data/years.ts` makes the training of someone who does not exist: every kind of part, plans, records, skills, weights, workouts and nights, up to a day you choose, the same each time. It is never in the built app (`e2e/build.spec.ts`).

- **`npm run dev`** has 3 years of it, up to today, in the SQLite of Node behind the development server. What you write stays until the server stops. `CHALKER_YEARS=8 npm run dev` for more, `0` for a new athlete.
- **A browser test or a screenshot**: `await androidWithYears(page)` of `e2e/years.ts`, before `page.goto`. The day is always 24 December 2026, or the one you give.
- **A unit test** of a reader or of a page: `fillYears(data, { today })`, and `tests/data/useData.test.tsx` for a page in the frame. `vi.setSystemTime` fixes the day.

### Measure

`tests/data/speed.test.ts` reads 5 years in several ways. On a computer it says little: on a phone, each query crosses the bridge of Capacitor. [Run the tests on Android](write-a-migration-of-the-app.md#3-run-the-tests-on-android): the lines « Speed » give the time of each reading. They use databases of their own; those of « Chalker test » stay.

### The first arrival

A phone that holds nothing of the athlete's opens on the first arrival (`/start`), not on Accueil (`src/logbook.ts`).

- **A browser test** with `android(page)` has a logbook already, with nothing in it, as with `androidWithYears`. To see the arrival: `android(page, undefined, nodeSqlite())`.
- **`npm run dev`** never shows it: a browser is taken to have a logbook.
- **Erasing everything** ends with `startAgain()` of `src/logbook.ts`, once the database holds nothing of the athlete's (`eraseEverything` of `src/data/erase.ts`), and the phone is signed out. Something of the athlete's kept outside the database, in `localStorage`, another database or a file, is removed there or in `startAgain()`.

## Back

The back button of Android and a link to `BACK` do the same: the page before, then the tab, then Accueil, then out of the app. A dialog or a sheet (`Modal`) closes by itself. For anything else, such as a form in steps:

```tsx
useBack(step > 0, () => setStep(step - 1)); // while it is true, back does this and nothing else
```

Once a form is saved, `openInPlace(old, address)` of `navigation.ts` closes the pages that the change has made old (those on top for which `old` is true), then opens `address`: back does not return to a form that was sent.

## Reminders of the planned sessions

No screen says anything about them: `src/reminders/` reads the plans after every write, and the phone matches them (`ReminderCenter.java`), also after a restart, an update or a change of clock or time zone. To see them on an emulator, turn them on in Profil, plan a session and move the clock.

## During a session

The run says so in one place, `sessionInProgress.set(true)`, then `false` when the session is saved or left. No update is offered in between. `holdReminders(id)` of `src/reminders/reminders.ts`, then `holdReminders(null)`, keeps the session being done from being reminded of itself.
