# 0041. A photo of the whiteboard is read by a vision model and shown as a session to review

- Status: accepted by the owner on 2026-12-15; amended the same day by the owner: a part read from a photo is saved with `source_kind = image` and, in `source_text`, the block's text as read, unchanged by later edits, in place of `manual`; the description stays editable (ADR 0006); amended on 2026-12-16 by the owner: the photo is read by a Mistral vision model instead of Gemini (#507); amended by [0052](0052-one-new-session-button.md) on 2026-12-18 (where the photo is chosen: « Quel WOD ? » instead of the action sheet); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-15
- Issues: #49 (epic), #423, #425, #426, #427, #428, #432
- Builds on: [0002](0002-server-rendered-razor-pages-with-htmx.md), [0006](0006-session-parts-in-one-table.md), [0008](0008-workout-text-parsing.md), [0025](0025-offline-mode.md)

## Context

After a WOD the owner wants to take a photo of the box's whiteboard and get the session filled in. The board is written by hand and shows the WOD, sometimes the Renfo, the prescriptions (the men's and women's loads, and levels such as Rx, Inter and Beginner), and the scores of the athletes, with the load written next to a score. ADR 0008 deferred reading text with a rule-based parser and rejected a language model for pasted text, because the stories needed exact, testable proposals. For a photo of handwriting there is no deterministic alternative: an OCR run on the homelab reads handwriting badly, and the rules of ADR 0008 start from text.

The homelab already runs LiteLLM, which exposes models behind an OpenAI-compatible API: `gemini-flash` (Gemini Flash) at first, and since 2026-12-16 `board-reader` (Mistral Medium 3.1).

## Decision

**A vision model reads the photo; its answer is a proposal, never a session.** The server sends the photo to an OpenAI-compatible endpoint (`/v1/chat/completions`, an `image_url` data URI, a JSON response format, `reasoning_effort` set to `low` by default so that a reasoning model thinks as little as it accepts (#491), `off` for a model that does not reason, such as Mistral Medium; no temperature, which Gemini 3 models refuse through LiteLLM) and turns the answer into a pre-filled session form. This is the image source that ADR 0008 left a seam for: it feeds the same review step, which is the ordinary session form. Nothing is stored until the athlete saves, and the ordinary validation applies.

**The photo is never kept.** It is read from the request into memory, sent, and dropped. It is not written to disk or to the database, not logged (only the duration of the reading and the size sent are, #491) and not cached (the service worker does not cache a POST). Only what the athlete saves is stored. The detected text is copied into the part's description, which the athlete may edit; a saved part read from the photo has `source_kind = image` and keeps the text as read in `source_text` (ADR 0006, #462).

**What is sent:** the photo reduced to a JPEG whose longest side is at most 1600 px (setting, #491; the original is never sent: the first-party script reduces it in the browser, and the server reduces a photo that arrives larger, with SkiaSharp), the instructions, and the athlete's first name (the `given_name` claim), so that the model can find their score. Nothing else about the athlete. The photo can show other people's names; the athlete accepted that on 2026-12-15.

**Where the model runs.** In the application, `board-reader` through LiteLLM on the cluster: Mistral Medium 3.1 (`mistral-medium-2508`), a vision model, with a key limited to that model (#424, homelab-kubernetes-apps#468). The base URL, key, model name, reasoning effort and image size are settings, so that a model can be changed without a release. Mistral reads images up to 1540 px on their longest side, so `MaxImageSide` is 1540. The key is on Mistral's free Experiment plan: **it requires accepting that Mistral uses the requests, photos included, to train its models.** The owner accepted this on 2026-12-16 for a few photos a month, as for Gemini's free tier before, and does not want a paid plan.

The first model was `gemini-flash` (`gemini-3.8-flash`, a preview model, on a free-tier key, accepted on 2026-12-15 on the same terms). Under load it answered `503 UNAVAILABLE`: on 2026-12-16 a reading failed after 28 s (three attempts, no fallback). The owner chose to move to Mistral rather than pay for Gemini (#507).

**The feature exists only when configured.** The settings group `PhotoReading` is null unless its URL and key are set. Without it, "Nouvelle séance" stays a plain link to the form, the photo handler answers 404, and nothing else changes. `Chalker__PhotoReading__Enabled=false` has the same effect with the settings left in place (they are still validated); the `read-photo` command ignores it.

**The page and the script.** "Nouvelle séance" is a link to the empty form; the first-party script opens an action sheet instead (design system D53) whose two photo rows are file choosers that reduce the photo, then send their form as soon as a file is chosen, the row saying that the photo is being read (the busy ring of design system actions). Choosing a photo therefore needs the script: it is a stated exception to architecture rule 3. The form is a plain multipart POST to a handler of the new-session page (not htmx), and the answer is the page itself, rendered pre-filled. Offline, the two rows are unavailable and say why, because reading needs the network and a photo cannot go through the outbox.

**The date.** The session is dated from the photo's metadata: the EXIF `DateTimeOriginal` of a JPEG. With no such date, or a date in the future, it is today in the athlete's time zone. A photo taken in the app carries today's date, so there is one rule. The date stays editable in the form.

**Failure never blocks.** An unreadable photo, an answer that is not valid against the schema, an answer with no block, a time-out (60 s by default), a refusal or any error from the service ends in the same place: a message and the empty form. The athlete's typed data is never lost, because there is none yet.

**Limits.** A photo is at most 10 MiB (configurable), as JPEG, PNG or WebP; each athlete may read at most 10 photos an hour (configurable), counted in memory and reset at a restart. Both are a guard against a loop or a stolen session, not a quota.

**What the reading returns.** One JSON object against a fixed schema. The first delivery uses the blocks and their text (#425); each story below adds fields it uses; the schema keeps them all so that nothing the board shows is dropped:

- `blocks[]`, in board order, one per part of the session: `kind` (`amrap`, `for_time`, `emom`, `strength`, `renfo`, `free`), `text` (what the board says for the block, as written), and the parameters of the kind that the board gives (duration, time cap, interval length and count) (#426).
- Per block, `movements[]` in order: the name as written, the abbreviation as written if any, the sets and reps, and `prescriptions[]` (#427): one entry per level written on the board (`rx`, `inter`, `beginner`, or the label as written) with the load for men and for women, in kilograms, when the board gives them. The prescriptions are **data in the reading and text in the part**; no prescription is chosen for the athlete (owner, 2026-12-15) and nothing in the interface asks for one.
- Per block, `athlete`: the result and the loads or movements written next to the first name given, or null when the name is not found (#428, #432); for an EMOM in max reps, the result includes `totalReps`, the total of reps written next to the name (#490). The scores of the others are not asked for and never used.

Names of movements are matched to the catalogue by the server, not by the model (#427): the model reads, the server decides.

## Alternatives considered

- **OCR on the homelab (Tesseract).** Local, but handwriting on a whiteboard photographed at an angle is exactly where it fails, and it would still need rules to turn lines into parts.
- **A local vision model on the homelab's Ollama.** Keeps the photo at home, but the available model is small and text-only, and a vision model large enough for handwriting does not fit the hardware. The setting for the base URL leaves room for it later.
- **Gemini Flash on the free tier.** The first choice (2026-12-15); dropped on 2026-12-16 because the preview model was often unavailable on the free tier, and the paid tier was not wanted.
- **Groq (Qwen vision), OpenRouter free models, Cloudflare Workers AI.** Free tiers with image input, considered on 2026-12-16; the owner chose Mistral. Each is a change of model in LiteLLM if Mistral does not read the boards well enough.
- **Calling a provider directly, without LiteLLM.** One service fewer, but a second key to keep, no common place to change the model, and no quota tracking.
- **Keeping the photo** to show it again with the session. More storage, more privacy exposure (other people's names), and nobody asked for it.
- **Rules instead of a model on the text.** Not applicable: there is no text before the reading.

## Consequences

- The reading is wrong sometimes. The review step is the ordinary form, and the detected text is kept in each part so nothing is lost; the quality is checked on real photos, not in unit tests (the tests use a stub of the service).
- Choosing a photo needs the script and the network; the rest of the application is unchanged. The action sheet is the one exception to architecture rule 3 of this feature.
- Part of the data leaves the homelab: the photo and the first name go to Mistral through LiteLLM (to Google until 2026-12-16).
- A free-plan key can be throttled or changed by Mistral; the failure path above is the answer, and another model is a change in LiteLLM.
- ADR 0008 stays deferred for pasted text; its seam (a proposal reviewed in the form) is what this ADR uses.
- The reading itself needs no table; recording where a part came from widened a check constraint (`image`, #462).

## Not verified

- The JSON-schema response format through LiteLLM for `board-reader` (Mistral) is stated from the LiteLLM documentation, not from a test against the cluster. #425 tests it against a stub, and the first real photo is the check.
- The quality on handwritten boards: only a handful of real photos exist, and the schema above is a proposal to be adjusted when they are read.
