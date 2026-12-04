# 0009. French-only UI without a localisation framework; fixed culture and time zone

- Status: proposed
- Date: 2026-12-04
- Issues: #1, #17, #26, #28, #33

## Context

The interface is in French only; a choice of language is an explicit non-goal (epic #1). Code, issues and documentation are in English. Domain terms (AMRAP, EMOM, For Time, Rx, Scaled, PR, 1RM) and lift and skill names are shown in English. Dates use the French format and decimals a comma. Loads must be accepted with a comma or a point (#47). Dates must not be in the future, and a session date has no time zone (epic #2), yet "today" has to be computed somewhere.

## Decision

**French text is written directly in the Razor pages.** There is no `IStringLocalizer`, no resource lookup by key in the views and no language negotiation.

**Text produced by C# code lives in one French string table**: validation messages, parser notes, score wording ("reps", the word for intervals), state names, family names. The framework's own default messages for binding and validation are replaced there too, so no English sentence reaches the athlete. A test fails if a family key or a parser note code has no entry.

**Terms that stay in English are constants**, not translations.

**The culture is fixed to `fr-FR`** for every request, whatever the browser sends. Pages declare `lang="fr"`.

**Numbers typed by the athlete do not rely on culture binding.** Loads and durations are domain value types with one parsing rule each:

- a load accepts a comma or a point and at most two decimals;
- a duration accepts minutes and seconds.

The forms and the text parser both use these types. Load fields are text inputs with a decimal keypad hint, not `type="number"`, because browsers submit numeric inputs with a point, which French culture binding rejects. Date fields use the native date input, whose submitted value is always ISO 8601; a test covers its binding under `fr-FR`.

**"Today" is the current date in one configured time zone**, `Chalker__TimeZone`, default `Europe/Paris`. It pre-fills date fields and defines "not in the future". Stored session, record and achievement dates remain plain dates. Timestamps (created, modified) are stored in UTC and displayed in the configured zone.

**The runtime image includes ICU and time-zone data** (ADR 0011). Invariant-globalisation mode is not used.

## Alternatives considered

- **Resource files and `IStringLocalizer` from the start.** The standard answer when a second language is expected. Here it would put a key between the developer and every sentence, for a requirement the owner has excluded. If a second language is ever wanted, extracting the text from about thirty pages is a mechanical task.
- **Culture taken from the browser's `Accept-Language`.** A friend's phone set to English would get English dates and decimal points inside French sentences.
- **`type="number"` for loads with invariant-culture binding.** Works for typing, but shows a decimal point or comma depending on the phone and still needs a second rule for the parser.
- **"Today" from the browser.** Needs a script and trusts the client for a validation rule.
- **"Today" in UTC.** Wrong for an hour or two around midnight in France, exactly when someone logs a late session.

## Consequences

- One sentence, one place: page text in the page, code text in the string table. Reviewing wording means reading Razor files.
- All athletes share one time zone. A friend logging from another zone may see "today" off by one near midnight. Accepted for a group that trains together; a per-athlete zone would be a new story.
- Log lines are written in the request culture too, so a decimal may appear with a comma in a log message. Structured log fields are unaffected.
- Changing the time zone setting does not change stored dates.
