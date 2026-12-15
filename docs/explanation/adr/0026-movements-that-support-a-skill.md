# 0026. Each skill lists the movements that build towards it

- Status: accepted by the owner on 2026-12-15; the limit of four movements a skill is superseded by [0035](0035-types-of-renfo.md)
- Date: 2026-12-13

## Context

Chalker is to propose strength sessions that work towards a skill. Nothing linked a skill to a movement. Muscle levels are not enough: skills have no muscles, and shared muscles do not measure what carries over to a skill.

## Decision

- A skill of `seed/skills.json` lists up to four movements, each with a level and what the link rests on (`supportedBy`). The catalogue checks the names against `movements.json` at startup.
- The ranking is signed off by the owner and changed by a pull request. It stays in memory, like the rest of the tree ([0007](0007-catalogues-and-derived-state.md)).
- The skill page shows the names only. The evidence is for a later page, which would also explain the muscle levels.

## Alternatives considered

- **Deriving the link from muscle levels**: needs muscles on skills and says nothing about transfer.
- **A table**: nothing is entered by athletes, so a file and a pull request suffice.

## Consequences

- Most links are inferred from anatomy, not measured. They are suggestions.
- Renaming a seeded movement must also rename it here, or the application does not start.
