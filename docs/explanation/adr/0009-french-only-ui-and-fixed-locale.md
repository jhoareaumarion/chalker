# 0009. French-only UI through IStringLocalizer; fixed culture and time zone

- Status: accepted by the owner on 2026-12-04, with the localisation mechanism changed from the proposal; Rx and Scaled left the app on 2026-12-06 (#39 closed as not planned), so they are no longer displayed terms, except for the versions of a benchmark (Rx, Scaled, Beginner; [0047](0047-benchmarks.md), 2026-12-17); the stored session date rule is superseded by [0018](0018-session-time-of-day.md) on 2026-12-07 (a session has a time of day); the one zone for everyone is superseded by [0043](0043-time-zone-per-athlete.md) (each athlete chooses theirs, #124)
- Date: 2026-12-04
- Issues: #1, #17, #26, #28, #33

## Context

The interface is in French only; a choice of language is an explicit non-goal (epic #1). Code, issues and documentation are in English. Domain terms (AMRAP, EMOM, For Time, Rx, Scaled, PR, 1RM) and lift and skill names are shown in English. Dates use the French format and decimals a comma. A French athlete types a load with a comma; phones and habits also produce a point. Dates must not be in the future, and a session date has no time zone (epic #2), yet "today" has to be computed somewhere. The owner has confirmed the answer to that: one configurable time zone for everyone, default `Europe/Paris`.

The architect proposed writing the French text directly in the pages, with no localisation framework, because a second language is excluded. The owner decided otherwise: "use IStringLocalizer but propose only french for now". The mechanism below is the owner's choice.

## Decision

**All interface text goes through ASP.NET Core's localisation (`IStringLocalizer`) and comes from resource files. French is the only culture provided.** No French sentence is written in a Razor page or in C# code.

**Where the text lives.** Resource files (`.resx`) under `src/Chalker.Web/Resources/`, one per feature area, not one per page: common (navigation, buttons, dates), sign-in and errors, sessions, PRs, lifts, skills, profile, validation. Each file is the French resource (`<Area>.fr.resx`). There is no neutral-culture file.

**Keys are symbolic names**, such as `Sessions.New.Title`, not English sentences. The acceptance criteria quote labels in English to give their meaning; those quotes are not keys.

**How pages get their text.** A page injects the localiser of its area (and the common one) and asks for a key. Text with a variable part is a resource with placeholders. Resources contain no HTML. The one first-party script contains no text: anything it shows was rendered by the server.

**How code-produced messages get their text.** `Chalker.Domain` never produces a sentence. Validation rules return a code and its values (for example "time exceeds cap", with the two durations); the web project turns a code into French through the validation resources. Score summaries are assembled from numbers, the English terms and the few French words the web project supplies from resources.

**Framework messages.** The messages ASP.NET Core produces itself for model binding and validation attributes are all replaced from the validation resources, so no English sentence reaches the athlete.

**The error pages are ordinary pages**, rendered with the same resources. They are public and contain no data (ADR 0004).

**Not translated, and not in resource files:**

- the domain terms that stay in English, which are constants;
- lift names and skill names, which are data;
- French family names of the skill tree *are* resources, keyed by family key (ADR 0007).

**The culture is fixed to `fr-FR`.** It is the default and the only supported culture, for text, formatting and parsing alike. No culture is read from the browser, a cookie or the URL. Pages declare `lang="fr"`.

**A missing key is a defect, and is made loud.**

- In development and in tests, asking for a key that has no French resource throws. Any test that renders the page fails.
- In production it logs a warning and shows the key name, which is visibly wrong and not a plausible sentence.
- A unit test reads the resource files and fails on an empty value, and on any validation code, skill family key or skill state that has no resource.

**Numbers typed by the athlete do not rely on culture binding.** Loads and durations are domain value types with one parsing rule each:

- a load accepts a comma or a point and at most two decimals;
- a duration accepts minutes and seconds.

Every form uses these types, and the deferred text parser (ADR 0008) will too. Load fields are text inputs with a decimal keypad hint, not `type="number"`, because browsers submit numeric inputs with a point, which French culture binding rejects. Date fields use the native date input, whose submitted value is always ISO 8601; a test covers its binding under `fr-FR`.

**"Today" is the current date in one configured time zone** (confirmed by the owner): the setting `Chalker__TimeZone`, default `Europe/Paris`, the same zone for every athlete. It pre-fills date fields and defines "not in the future". Stored session, record and achievement dates remain plain dates. Timestamps (created, modified) are stored in UTC and displayed in the configured zone.

**The runtime image includes ICU and time-zone data** (ADR 0011). Invariant-globalisation mode is not used.

## Alternatives considered

- **French written directly in the pages, with one string table for code-produced text (the architect's proposal).** Fewer files and no key between the developer and a sentence, on the grounds that a second language is a non-goal. The owner chose the localisation mechanism instead, which keeps the pages free of text and the cost of a second language low.
- **English sentences as keys** (the framework's documented convention, where a missing translation falls back to the key). With French only, the fallback would be an English sentence that looks intentional. Symbolic keys fail visibly, and a change of English wording cannot silently break a lookup.
- **One resource file per page.** The framework's default for view localisation. About thirty small files, with common words repeated across them.
- **One resource file for everything.** A single large file that every pull request edits.
- **Gettext-style PO files from a third-party library.** They handle plural forms, which `.resx` does not, at the price of a dependency outside the framework.
- **Culture taken from the browser's `Accept-Language`.** A friend's phone set to English would get English dates and decimal points around French text.
- **`type="number"` for loads with invariant-culture binding.** Works for typing, but shows a decimal point or comma depending on the phone and would need a second rule for any text parsed later.
- **"Today" from the browser, or in UTC.** The first needs a script and trusts the client for a validation rule; the second is wrong for an hour or two around midnight in France.

## Consequences

- Wording is reviewed in the resource files, one per feature area. A change of wording is a change to a `.resx` file and touches no page.
- Reading a page shows keys, not sentences. Key names must say what the text is for.
- `.resx` has no plural forms. A text that depends on a count needs one resource per form ("1 intervalle", "{0} intervalles") and a choice in code.
- A page under development fails in tests until its keys exist. That is the intended pressure.
- **Adding a second language later** would need: one more resource file per area; the culture added to the supported list; a decision on how an athlete's language is chosen and remembered, which is a product story; `lang` set per request; and a review of the formats, since dates, decimals and the load and duration parsing are specified for French today. The pages and the domain would not change. The domain terms and the lift and skill names stay untranslated in any language.
- All athletes share one time zone. A friend logging from another zone may see "today" off by one near midnight. Accepted by the owner; a per-athlete zone would be a new story.
- Log lines are written in the request culture too, so a decimal may appear with a comma in a log message. Structured log fields are unaffected.
- Changing the time zone setting does not change stored dates.

## Not verified

- Nothing was built. In particular, replacing every framework binding and validation message through resources is described from the framework's documented extension points, not from a prototype.
