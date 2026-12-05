# 0008. Rule-based workout text parser behind a part-proposal seam

- Status: deferred
- Date: 2026-12-04
- Issues: #45, #46, #47, #48, #49

> **Deferred.** The owner has put parsing off for now ("let parsing off for now"); stories #45 to #48 have left the session logging milestone (M1 then, M3 since 2026-12-05) and v1 is manual structured entry only. Nothing in this ADR is to be built yet. The text below is kept as the proposed direction for when the feature is picked up, and must be re-read against the stories as they stand then. The one part of it that v1 does carry is in the data model: `session_parts.source_kind` and `source_text` exist from the first migration (ADR 0006).

## Context

The owner wants athletes to type or paste a workout as text, have Chalker propose the structured fields, then review and confirm. The raw text is always kept. Later, a workout will be imported from an Instagram story image through the same review step (#49).

Stories #45 to #48 are not yet `ready`: the owner still has to confirm their scope and supply real example texts. What they fix so far: one text gives one part; the fields proposed are the part type, its parameters, the score and the level; movements, reps and loads inside the workout are not parsed (the one exception is an EMOM load); unrecognised text falls back to a Free-form part; nothing is stored before the athlete confirms and then saves the session. Each criterion is an exact example with an exact expected proposal.

This ADR decides the shape of the component. It does not depend on the answers still pending.

## Decision

**The seam is the part proposal.** A `PartProposal` is the only thing the review step knows about. It contains:

- the proposed part type;
- each field of that type, as a value or as "missing";
- the proposed description;
- the proposed level, or none;
- notes for the athlete, as codes that the interface turns into French text (type not recognised, time exceeds the cap, result inconsistent with the intervals);
- the origin: the kind of source and the original text.

A proposal may be incomplete or inconsistent. A saved part may not. Confirming a proposal copies its values into the session form, where the ordinary validation of manual entry applies. There is one set of rules, and it is the form's.

**A source is anything that produces proposals.** In v1 there is one: the text parser. A source for images (#49) will turn an image into text and candidate values, then into proposals, and feed the same review step. A source that yields several parts yields several proposals, reviewed one at a time. Sources may be slow or fail, so the contract is asynchronous even though the text parser is not.

**The text parser is rule-based, pure and deterministic.** It lives in `Chalker.Domain`, does no input or output, and returns the same proposal for the same text. It is built as one recogniser per part type (AMRAP, For Time, EMOM), tried in turn, with Free-form as the fallback, plus a pass for the level that applies to any scored type. Each recogniser ships with its story, which is how #45's rule "For Time and EMOM fall back to Free-form until their stories ship" comes for free.

**Text is normalised before matching** (case, spacing around punctuation, typographic apostrophes and minute marks, decimal comma). Loads and durations are read with the same value types that the forms use (ADR 0009), so "62,5" means the same in both places.

**The examples are the specification.** The example texts of #45 to #48 are a table of input and expected proposal in the unit tests. Real examples from the owner are added as rows.

**The review step keeps no state on the server.** The text is posted, the proposal is returned as a fragment of the session form, and the original text travels in the form until the session is saved (ADR 0002). `source_text` is then stored with the part and is not altered by later edits (ADR 0006).

## Alternatives considered

- **A language model** (the homelab runs LiteLLM). Better on messy text, but not deterministic, so the stories' exact examples could not be guaranteed by a test; it adds a runtime dependency and latency to a form on a phone, and it sends athletes' text to a model. The seam leaves room to add such a source later, behind the same review step, if rules prove too brittle on real texts. That would be a new ADR.
- **A parser-generator or formal grammar.** The inputs are short lines with loose punctuation and two languages; a grammar is heavier to change than a few recognisers with a test table.
- **Parsing in the browser.** A second implementation in JavaScript of rules that already exist in C#, with no access to the shared value types and a larger script to audit under the CSP.
- **Making the parser's output a saved part directly.** The stories need "missing" and "inconsistent" to be shown in the review, which a valid part cannot express.

## Consequences

- The parser will be wrong on text it has not seen; the review step exists for that. Its quality is the size of the example table, so the owner's real examples matter more than the technique.
- Adding a pattern is a row in the table and a change to one recogniser, with no migration.
- The original text travels through the browser between review and save. The athlete could alter it; it is their own data.
- #49 will need decisions that this ADR does not make: how the image arrives, where text extraction runs, whether the image is kept. None of them changes the review step or the saved part beyond a new `source_kind`.
- If the owner decides that confirming should save the session directly (open question in #45), only the page flow changes; the proposal and the parser do not.
