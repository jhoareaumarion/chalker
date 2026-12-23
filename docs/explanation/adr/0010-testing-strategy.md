# 0010. Three test layers; real PostgreSQL and a stub identity provider

- Status: accepted by the owner on 2026-12-04; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-04
- Issues: #6, #17, #22, and every data story from M1 Rep-max PRs

## Context

One maintainer, no on-call: the tests are the safety net. Several acceptance criteria are themselves tests: the route enumeration and the isolation helper (#22), the seed-tree check (#29). Others are easiest to prove at a particular level: PR derivation in memory, sign-in over HTTP, "no horizontal scrolling at 360 px" in a browser.

Versions on NuGet on 2026-12-04: `xunit.v3` 4.0.4, `Microsoft.AspNetCore.Mvc.Testing` 11.0.0, `Testcontainers.PostgreSql` 4.17.0, `Microsoft.Playwright` 1.65.2. The runtime is .NET 11 (ADR 0001). `xunit.v3` targets .NET 8 and `Testcontainers.PostgreSql` up to .NET 10; both are expected to run on .NET 11 unchanged.

## Decision

**Layer 1: domain unit tests (`Chalker.Domain.Tests`).** No database, no HTTP. They cover validation rules, score formatting, PR derivation, skill states and layout, the seed-tree validator run on the committed files, the completeness of the French resource files (no empty value; a resource for every validation code, skill family and skill state, ADR 0009), and the rule that `Chalker.Domain` references no infrastructure. Most acceptance criteria that are rules are proven here. Deferred with the feature: the text parser's table of example texts and expected proposals (ADR 0008) will belong to this layer.

**Layer 2: integration tests (`Chalker.Web.Tests`).** The real application, in process, through `WebApplicationFactory`, against a real PostgreSQL 18 started by Testcontainers and migrated by the same code as `migrate`.

- *Sign-in goes through the real OIDC handler.* A stub identity provider runs inside the test process: discovery document, signing keys, authorisation and token endpoints, end-session endpoint. Tests choose the user, the groups and the faults (wrong state, wrong issuer, wrong audience, expired token, provider unreachable). There is no test-only authentication scheme in the application.
- *Security suite (#22)*, written once in M0 and applied to every later route automatically:
  - route enumeration: every endpoint in the endpoint data source, requested without a session, answers with a sign-in redirect, or 401 for an htmx request, unless it is on the public list; a fixed list of paths handled outside routing (the OIDC callbacks) is probed as well;
  - every endpoint that is not a GET refuses a request without an antiforgery token with 403;
  - security headers on every response;
  - no stack trace, SQL or token in error responses; no token or session identifier in captured logs.
- *Text*: in the test environment a missing French resource throws (ADR 0009), so every page a test renders is also checked for missing keys.
- *Isolation (ADR 0005)*: the model test, the source test, the isolation helper, and the coverage test that requires an isolation case for every route with an identifier.
- *Page behaviour*: each story's flows, asserted on the returned HTML.

**Layer 3: browser tests (`Chalker.E2E.Tests`).** Playwright, Chromium only, against the running application with the stub identity provider and a throwaway database. Deliberately small:

- one happy path per feature area, at a 360 px viewport, asserting that the page does not scroll horizontally (#26, #35, #41; #45 when it is picked up);
- the htmx interactions of the session form;
- any CSP violation or console error fails the test.

*Amended on 2026-12-20 (#787).* The layer had grown to 142 tests, most of the time of CI. Before adding one, the pull request answers three questions: is the journey already covered, or can an existing test be extended; does it need a browser, or would a test of layer 1 or 2 do; how long does it take, and in which half of the CI split. Classes run at the same time, the tests of one class one after the other. The test server removes the pause the service worker makes between two copied pages, which the application keeps: it was 13 s in every test that waits for the copies.

**The image is tested as an image.** The pipeline starts the built container with a read-only root file system and a non-root user, runs `migrate` against a PostgreSQL service, and calls `/healthz` and `/readyz` (#16).

**What runs when.** Layers 1 and 2 on every pull request (#6). Layer 3 and the image check on every pull request as well, unless they prove too slow; in that case they move to merges to `main`, and the pull request that moves them says so.

## Alternatives considered

- **EF Core's in-memory provider or SQLite for tests.** Fast, but neither enforces check constraints, `numeric` precision or the unique rules the same way, and the model leans on them (ADR 0006).
- **A test authentication handler that injects a user.** Much simpler, and it would leave the OIDC configuration, the group gate and the session store untested, where a mistake is a security hole. Signing in through the stub costs a few milliseconds.
- **A real Keycloak in a container for every run.** Slow to start and it tests Keycloak. A manual check against the homelab's Keycloak is part of #17's review; a Keycloak with an imported realm is useful for local development and belongs in the tutorial.
- **No browser tests; check 360 px by hand.** Several stories carry that criterion and the CSP is easy to break invisibly. A handful of browser tests is cheaper than repeating the manual check for every pull request.
- **Component-level HTML snapshot tests.** They break on every markup change and prove little.

## Consequences

- Running the integration tests needs Docker, on the developer's machine and in CI.
- The stub identity provider is test code to maintain. It is small, and it lets the criteria of #17 and #19 be proven without a network.
- A new route gets the security suite without anyone writing a test for it, and fails the build until it has an isolation case if it takes an identifier.
- The public list in the route-enumeration test is the single reviewed definition of what is reachable without signing in.
- Browser tests are the slowest and the most fragile layer. The rule is to keep them few and to push assertions down a layer whenever possible.

## Not verified

- Package versions were read from NuGet; none was installed or run. That the test libraries run on .NET 11 will be shown by the first pipeline run (#6).
