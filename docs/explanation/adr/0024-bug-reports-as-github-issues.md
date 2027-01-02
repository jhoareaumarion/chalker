# 0024. Bug reports become GitHub issues

- Status: accepted by the owner on 2026-12-15; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-13
- Issues: #180, #418, #1390
- Amends: in [0004](0004-oidc-server-side-session-and-group-gate.md), the scopes and "email is neither read nor stored": the `email` scope is asked, and `email`, `given_name` and `family_name` are kept in the server-side session
- Amended (2026-12-15, #418): the same token and repository also receive a `data-request` issue each time an athlete adds a movement or a lift, right after it is saved, so that the operator gives it its muscle levels and data. The issue holds the name in a code block, whether it is a lift and the date; no athlete name, address or id. The call is bounded to 5 seconds and a failure is only logged, with the movement id: the movement is kept and a lost request is not retried. Without a token nothing is posted.
- Amended (2026-12-26, #1134): the Android app sends its reports to `POST /api/v1/reports`, which makes the same issue with the same token: the athlete's name, the versions, the model of the phone and, if the athlete adds it, a diagnosis of technical facts that they read first; no email address. A report sent again after a lost answer is known by an id kept in memory, not stored.
- Amended (2027-01-01, #1390): a movement or a lift added in the Android app is asked for as on the site, by itself, through `POST /api/v1/movements`: the same `data-request` issue, which names neither the athlete nor the phone. Unlike the site's, a request that could not leave waits on the phone. Nothing joins the catalogue of the site, so two athletes who add the same movement make two issues.

## Context

Athletes need a way to report a bug from Chalker, without a GitHub account. The maintainer works from GitHub issues.

## Decision

`/bug-report` posts the report to the GitHub REST API, which creates an issue labelled `bug` in a private repository (`jhoareaumarion/chalker-feedbacks`). The token is a fine-grained one limited to that repository, with "Issues: read and write". Nothing is stored in Chalker's database.

The issue carries the athlete's name and email address, so the repository must stay private. To know the address, Chalker asks for the `email` scope and keeps `email`, `given_name` and `family_name` in the server-side session only.

## Alternatives considered

- A link to a prefilled GitHub issue: every athlete would need an account and access to the repository.
- Email: the maintainer would copy reports into issues by hand.
- A table in Chalker: one more thing to read and back up.

## Consequences

- The pod must reach `api.github.com`. When it cannot, the athlete is told and keeps the text.
- The token expires and must be renewed. Without a token the page and its link do not exist.
