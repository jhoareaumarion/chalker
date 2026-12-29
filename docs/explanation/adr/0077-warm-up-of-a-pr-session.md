# 0077. In the app, a PR session starts with a general warm-up

- Status: accepted by the owner on 2026-12-29
- Date: 2026-12-29
- Issues: #1384
- Amends: [0045](0045-pr-session-and-pr-offers.md), the parts of a proposed PR session, for the app only
- Builds on: [0066](0066-local-first-app.md), [0074](0074-warm-up-of-unlocked-movements.md)

## Context

A proposed PR session holds one Force part per lift, each with its ramp (0045). Nothing comes before the first bar, while a proposed Renfo starts with a warm-up part. 0045 does not say why.

The [research](../../reference/pr-attempts.md) supports a general warm-up when it is light and short: added before the specific sets, it raised a leg press 1RM by 8.4 % in one study of 13 people; 15 minutes at moderate intensity lowered it in another.

The site is frozen: what follows is for the app only.

## Decision

1. **A proposed PR session starts with the warm-up part of a proposed Renfo**: 4 minutes of a general movement, then easy movements for the principal muscles of the chosen lifts, with the choice and the dose of 0074. It is one part, whatever the number of lifts.
2. **The length of the session counts it**, 10 minutes, as in a Renfo. An athlete who removes the part sees the length without it.
3. **The ramp, the attempts and the cap of each lift do not change**, nor does the limit of 3 lifts.

## Consequences

- Three lifts at 1RM go from 60 to 70 minutes.
- A PR session has no place, so the general movement may need a machine the athlete does not have; they change it like any other.
- The comparison with the site covers the Force parts only; tests of the app cover the warm-up.

## Alternatives considered

- **A line of advice, without a part.** The run would not lead the athlete through it, and the length would still leave it out.
- **A warm-up of its own, shorter.** A second set of rules to keep, for a few minutes less.
- **Two lifts at most, to stay within the hour.** The athlete chooses their lifts and sees the length.
