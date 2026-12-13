# 0024. Bug reports become GitHub issues

Status: proposed (2026-12-13)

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
