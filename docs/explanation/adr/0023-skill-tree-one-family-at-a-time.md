# 0023. The skill tree is drawn one family at a time on a phone

Status: proposed, 2026-12-13.

## Context

[0007](0007-catalogues-and-derived-state.md) lays the tree out on one grid for all families. With 34 skills that drawing is 1876 px wide. At 375 by 667 px its first screen showed no skill at all, and reading it took scrolling in both directions.

## Decision

- The tree view draws one family per page, 320 units wide with at most three columns, scrolled vertically only.
- A prerequisite or a follower in another family is a reference node that links to that family's tree.
- The whole tree stays, offered from 50rem.
- Ranks still come from the longest prerequisite chain, so an easier skill is above a harder one. A skill may be placed lower than its rank to fit three columns.

## Consequences

- One URL per family, and no script.
- The seed file needs a column, and sometimes a row, per skill for the family drawing. The validator checks that no family exceeds three columns and that no skill is above a prerequisite.
- The route of a link that passes a row has to avoid the nodes (one case today: Kipping pull-up to Strict pull-up).
