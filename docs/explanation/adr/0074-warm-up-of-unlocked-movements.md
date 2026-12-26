# 0074. In the app, a warm-up holds only movements the athlete has unlocked

- Status: proposed; built before it is accepted, as the owner asked on 2026-12-26
- Date: 2026-12-26
- Issues: #1361
- Amends: [0028](0028-warm-up-for-strength-and-renfo.md) and [0029](0029-planned-sessions-and-proposed-renfo.md), the choice and the dose of the warm-up, for the app only
- Builds on: [0066](0066-local-first-app.md), [0073](0073-reps-of-a-movement-without-a-load.md)

## Context

The warm-up of a proposed Renfo is chosen from the muscles it works and the place (0028), not from what the athlete can do. Push-up and Knee push-up have the same principal muscles, and Push-up comes first in the list, so Knee push-up is never chosen: an athlete who cannot do a push-up is asked for sets of 10.

Ten reps is also the whole goal of the skill Push-up: just unlocked, it is a maximal set, not a warm-up. And the number of sets fills 6 minutes whatever the number of movements, so a movement alone is asked 6 times.

The site is frozen: what follows is for the app only.

## Decision

1. **A targeted movement that is a skill of the tree is chosen only when the skill is achieved.** Started is not enough. The choice then goes on as in 0028 among those left: Push-up, else Knee push-up, else Scap push-up, which is not in the tree.
2. **Cossack squat asks for Walking lunge**, which asks for Air squat. It is not in the tree, but it is harder than both and would take their place.
3. **A movement of the tree is asked at half of the goal of its skill**, rounded up: 5 push-ups, 10 air squats, 15 s of hollow hold. The others keep 10 reps or 30 s.
4. **A movement is asked 3 times at most.**

## Consequences

- With few skills unlocked, a muscle may be warmed up by the general movement only, or by none when no movement left works it.
- The length announced stays 10 minutes; with one targeted movement the warm-up is shorter.
- An athlete who has not marked their skills gets the easiest movements.
- The comparison with the site keeps the rule of the site (`asSite`); tests of the app cover this one.

## Alternatives considered

- **Half of the athlete's best**, as in 0073. The level stops at the goal, so it differs only for those who did more in a Renfo; a warm-up has no need to grow with them.
- **Put Knee push-up before Push-up in the list.** Everyone would then get the easier one, and the other skills would stay unchecked.
- **Allow a started skill, with fewer reps.** Close to the athlete's limit, it tires them before the work.
