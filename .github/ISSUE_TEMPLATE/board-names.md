---
name: Board names
about: Names read from a board photo that did not end up as the right movement
title: "Board names: <date of the board>"
labels: task, area:import, model:sonnet
---

Never attach the photo: it shows other people's names. Paste the table printed by `dotnet run --project src/Chalker.Web -- read-photo <photo> --table` below, and correct the right column.

Board of: <date, YYYY-MM-DD>

| Name as read | Movement expected (catalogue name, or `unknown`) |
| --- | --- |
| `Max DOUBLE UNDERS` | Double under |

Add one row per name. Optional: the text of the block when the name is an abbreviation with several meanings.

## Acceptance criteria

- [ ] The rows are added to `tests/Chalker.Web.Tests/BoardNames/board-names.json`.
- [ ] Rules or aliases are added until they pass.
- [ ] Nothing else changes.

How: [amend the board name filter](../../docs/how-to/amend-the-board-name-filter.md).
