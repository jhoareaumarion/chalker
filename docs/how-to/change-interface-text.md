# Add or change interface text

Every word Chalker shows comes from a French resource file ([ADR 0009](../explanation/adr/0009-french-only-ui-and-fixed-locale.md)). Pages and C# code contain keys, never sentences.

## Where the text lives

`src/Chalker.Web/Resources/`, one file per feature area, French only:

| File | For |
| --- | --- |
| `Common.fr.resx` | page titles, navigation, buttons, date formats, the home page |
| `Errors.fr.resx` | sign-in and the error pages |
| `Profile.fr.resx` | the profile page |
| `Lifts.fr.resx` | the lift catalogue |
| `Prs.fr.resx` | rep-max records, the lift page, PR messages |

Each file has a marker type of the same name in `Resources/Areas.cs`. A new area needs both: the `.fr.resx` file and `public sealed class <Area>;`.

## Change a wording

Edit the `<value>` in the resource file. No page changes.

## Add a text

1. Pick a symbolic key that says what the text is for: `Profile.JoinedAt`, `Status.404.Title`. Not an English sentence.
2. Add it to the area's file:

   ```xml
   <data name="Profile.JoinedAt" xml:space="preserve">
     <value>Membre depuis</value>
   </data>
   ```

3. Use it in the page through the area's localiser:

   ```cshtml
   @inject IStringLocalizer<Profile> T
   <dt>@T["Profile.JoinedAt"]</dt>
   ```

## Rules

- **A variable part is a slot**, not fragments glued together: `Bienvenue, {0}` with `@T["Home.Welcome", name]`.
- **No HTML in a resource.** Structure stays in the page.
- **Counts need two texts**, because `.resx` has no plural forms: `Sessions.Count.One` = `1 séance`, `Sessions.Count.Other` = `{0} séances`, and the page chooses.
- **Terms kept in English** (AMRAP, EMOM, For Time, PR, 1RM) and lift and skill names are not resources.

## In the app

The app (`app/`, [ADR 0066](../explanation/adr/0066-local-first-app.md)) follows the same rules, with one JSON file per area: `app/src/texts/<area>.fr.json`. `texts.ts` gives a function per area: `common("App.Name")`, and `area("Key", value)` for a text with slots, the value already formatted. A missing key fails `npm run typecheck`, a text written in a screen fails `npm run lint`, and an empty one fails `npm test`.

## What catches a mistake

- In development and in the tests, asking for a key that does not exist throws, so any test that renders the page fails. In production the key name is shown and a warning is logged.
- `ResourceFilesTests` fails on an empty value or a file that is not `.fr.resx`.
