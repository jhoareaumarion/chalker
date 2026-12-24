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
- **To open it**: a link, `href="#/sessions/12"`, in any component; or `open("/sessions/12")` of `navigation.ts` after an action. A link to a page that no file has yet opens « Rien à afficher », so two pages can be written in any order.
- **The title is an `<h1>`**: it takes the focus when the page opens.
- **The page underneath stays as it was**, with its fields and its scroll position. Its effects run again when it comes back: read there what may have changed. In a browser test, look inside `page.getByRole("main")`, which is the page on screen.
- **A page without the tabs**, a step to finish or to leave before anything else: `page("/import", Import, { alone: true })`. `restart("/", "/profile")` of `navigation.ts` leaves every open page for others.
- **Without a logbook, the app opens on `/start`** (`app/src/logbook.ts`): there is one once the row of `athletes` is written. A browser test has one unless it gives a database of its own.
- **Nothing goes under the clock**: the app is drawn behind the bars of Android. What sticks to the top of the screen starts at `env(safe-area-inset-top)`; `app.css` does it for the bars of the design system.

## Back

The back button of Android and a link to `BACK` do the same: the page before, then the tab, then Accueil, then out of the app. A dialog or a sheet (`Modal`) closes by itself. For anything else, such as a form in steps:

```tsx
useBack(step > 0, () => setStep(step - 1)); // while it is true, back does this and nothing else
```

## During a session

The run says so in one place, `sessionInProgress.set(true)`, then `false` when the session is saved or left. No update is offered in between.
