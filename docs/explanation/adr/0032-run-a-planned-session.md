# 0032. A planned session is run on its own page, by a script that keeps its progress on the phone

- Status: accepted by the owner on 2026-12-15; amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (a rest the athlete planned between two parts); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-13
- Issues: #264 to #269, epic #263
- Amends: in [0002](0002-server-rendered-razor-pages-with-htmx.md) and [0025](0025-offline-mode.md), the list of first-party scripts

## Context

The owner, 2026-12-13, wants to do a planned Renfo from the phone: part by part, set by set, with rest and effort timers, reps and loads corrected in one tap, and a session at the end that records what was done. The mockup `docs/ui-design/mockups/faire-renfo.html` was reviewed and changed with the owner the same day.

## Decision

**A page per planned session, `/sessions/{id}/run`.** It is offered from the day of the plan. The server renders every step of the session, in order; the script `/assets/run.js` shows one at a time. Without JavaScript the page is the list of what to do, with a link to the usual validation.

**The steps are derived in the domain, never stored.** A round of a Renfo part is each of its lines in order, each with its sets; a part done several times repeats the round, and the rest that would end the last round is left out. A Force part is its sets; a Free-form part is one step.

**A rest stands between two parts**, 2 minutes unless the athlete chose 1, 3 or 5 in their profile (#320, #332, owner, 2026-12-14), with what the next one needs. It belongs to the page, not to the steps: results are still reported by their index among the derived steps.

**Progress stays on the phone** until the end, in `localStorage`, under the session and the time it was last changed: an edited plan starts again. Timers are kept as end times, so a locked screen loses nothing. The script sends nothing during the run. « Quitter » drops that progress, after the athlete confirms.

**The end posts one form**: for each set, whether it was done, its reps and its load. The server applies it to the stored plan, under the rules of the session form. A plan done as written keeps its structure and only stops being planned. Otherwise a Renfo done round by round, several movements in turn, keeps its rounds as they were done (#824, owner, 2026-12-20): those alike that follow one another are one block of rounds ([0053](0053-wod-libre-step-by-step.md)), so "Refaire" and the next run go round by round too. Each line of any other part holds its done sets one after the other and the part is done once; so does a superset whose different rounds would take more than the 15 lines of a part. Sets skipped or not reached are left out, as are lines and parts with nothing done.

**The session is dated when the run started**, never in the future.

**The countdown, 3 or 5 seconds, is a setting of the athlete**, beside the other defaults. Sounds are made by the browser (Web Audio); no audio file.

**Without a network** the run needs the page kept by the service worker and the final post kept by the outbox of [0025](0025-offline-mode.md). The page of a plan due today is among the pages kept on the phone (#269). It is sent when Chalker is open with a network, without Background Sync, and a notification says when the server has it.

## Alternatives considered

- **Saving each set as it is done.** Needs the network at every set and leaves half-recorded sessions.
- **Running a session in the edit form.** The form is for typing; the run needs one large button.
- **A native app**, for sound with the screen locked. Out of proportion (ADR 0001).

## Consequences

- A run is lost if the phone's storage is cleared before it is validated.
- No sound when the screen is locked or the browser is in the background; an iPhone in silent mode may mute it.
- A changed plan loses the progress of a run begun on it.
- After a run that differed, the session shows the rounds or the sets done, not those planned. A superset saved before #824 stays told by sets.
