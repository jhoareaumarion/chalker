# 0004. OIDC against Keycloak, server-side sessions, group gate and CSRF

- Status: accepted by the owner on 2026-12-04; what stays on the device after sign-out is completed by [0025](0025-offline-mode.md); the 24-hour lifetime is superseded by [0042](0042-sign-in-lasts-30-days.md) (30 days as deployed); the Keycloak group as the condition of access is superseded by [0051](0051-access-by-keycloak-organization.md) (an organization); the scopes and "email is neither read nor stored" are amended by [0024](0024-bug-reports-as-github-issues.md); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-04
- Issues: #17, #19, #20, #22, #23

## Context

Decided by the owner: Chalker does OIDC itself against Keycloak as a confidential client (authorization code with PKCE), holds a server-side session, gates access on a Keycloak group, and identifies a user by issuer plus `sub`. There is no auth proxy in front of it.

The stories add: a 24-hour session (#17); sign-out that destroys the session on the server and ends the Keycloak session (#20); a 403 page with a sign-out link for a user outside the group, with no account created (#19); no token readable by browser JavaScript (#17); 403 on a state-changing request without a valid CSRF token (#22).

The homelab runs Keycloak 26.8.2 at `https://auth.hoareau-marion.eu`, realm `milkyway`.

## Decision

**Protocol.** ASP.NET Core's own OpenID Connect handler (`Microsoft.AspNetCore.Authentication.OpenIdConnect`, same version as the framework) with the cookie handler. Response type `code`, response mode `query`, PKCE S256, state and nonce validated by the handler, scopes `openid profile`. The response mode is set explicitly: the handler's default returns the code in a cross-site form POST, which this design has no need of and which would have to be reconciled with the cross-site request protection below. Signature, issuer, audience and expiry of the ID token are validated against the discovery document of the configured authority. Claims are read from the ID token only; the userinfo endpoint is not called.

**Session.** The cookie holds only a random session identifier. The authentication ticket is stored in PostgreSQL (table `auth_sessions`, through the cookie handler's ticket-store extension point), keyed by a hash of the identifier.

- Cookie: `__Host-` prefix, `Secure`, `HttpOnly`, `SameSite=Lax`, path `/`. It is persistent and expires with the session, so closing the browser does not sign the athlete out.
- Lifetime: 24 hours from sign-in, absolute, no sliding renewal, independent of the token lifetimes. After that the next request goes through Keycloak again.
- Of the tokens, only the ID token is kept, inside the server-side ticket, because Keycloak's logout needs it as `id_token_hint`. Access and refresh tokens are discarded at sign-in: Chalker calls no API with them.
- Sign-out is a POST that deletes the session row, clears the cookie and redirects to Keycloak's end-session endpoint. Keycloak returns the browser to `/`, which starts a fresh sign-in.
- Authenticated pages are sent with `Cache-Control: no-store`, so the back button after sign-out shows nothing.

**Group gate.** Authentication and authorisation are separate steps.

- Any user who completes the OIDC flow gets a session.
- At sign-in the configured claim (default `groups`) is searched for the configured value (default `chalker`), by exact match. Only then is the athlete created or refreshed (issuer plus `sub`; display name from `name`, falling back to `preferred_username`) and the session marked as belonging to that athlete. Email is neither read nor stored.
- The application's fallback authorisation policy requires an athlete. An endpoint that declares nothing is therefore protected. Public endpoints are an explicit, short list.
- A signed-in user who is not a member gets the 403 page, whose sign-out button works like any other. No athlete row exists for them. A missing claim is treated as non-membership.
- Membership is evaluated at sign-in only, so removal from the group takes effect within 24 hours, as #19 specifies.

**CSRF.** Two protections, both from the framework. ASP.NET Core antiforgery tokens on every POST, validated globally: this is the one #22 specifies and tests. In addition, ASP.NET Core 11 (ADR 0001) rejects by default a form POST that the browser marks as coming from another site; Chalker leaves it on and gives it no exceptions. The framework answers either failure with 400; Chalker maps both to 403, as #22 requires. No GET changes state. Sign-out is a POST.

**Public URL.** The scheme and host used to build redirect URIs come from configuration (`Chalker__PublicUrl`), not from request headers.

**Keycloak client** (operator's side, to be written up as a how-to): confidential client, standard flow only, PKCE S256 required, redirect URI `<PublicUrl>/signin-oidc`, post-logout redirect URI `<PublicUrl>/signout-callback-oidc`, and a group-membership mapper that adds `groups` to the ID token with "full group path" off.

## Alternatives considered

- **The default cookie session (the whole ticket encrypted in the cookie).** No table, but sign-out only deletes the browser's copy: a copied cookie keeps working until it expires. That is not "destroyed server-side" (#20).
- **Sessions in memory.** Every redeploy of the single replica would sign everyone out and lose any form being submitted at that moment.
- **Refusing the session to non-members.** Simpler on paper, but then the 403 page has no session to protect its sign-out POST, and the user stays signed in to Keycloak with no clean way out. A session without an athlete solves both.
- **Checking the group on every request** (userinfo or token refresh). #19 accepts 24 hours; it would mean keeping refresh tokens and depending on Keycloak for every page.
- **A third-party OIDC or BFF library, or reusing the homelab's oauth2-proxy.** The first adds a dependency for what the framework does; the second contradicts the owner's decision.

## Consequences

- The athlete row is written only at sign-in. A new display name appears at the next sign-in.
- A session row may have no athlete (a non-member). Expired rows are deleted during sign-in; no scheduled job is needed.
- The pod must reach the Keycloak public URL from inside the cluster (discovery, keys, token endpoint). The homelab's oauth2-proxy instances already do this with the same issuer URL.
- If Keycloak is down, existing sessions keep working and new sign-ins get the error page (in French, from the same resources as the rest, ADR 0009). Readiness does not depend on Keycloak.
- The error pages and the static assets are reachable without a session; #22 lists them among the public routes. The error pages are rendered pages with fixed text and no data.
- The display name is shown only to the athlete it belongs to (the signed-in header, the profile). No screen in v1 shows it to another athlete.
- Later group features (epic #5) need no change here: every member already has an athlete identity.
- Identity-library logging of personal data stays off, and a test checks that no token or session identifier reaches the logs during a sign-in.

## Not verified

- The header-based cross-site protection of ASP.NET Core 11 was read in its documentation, not run. Two points to check in #17 and #22: that it does not interfere with the OIDC callback now that the response mode is `query`, and that behind the gateway it sees the public scheme and host (its fallback for old browsers compares the `Origin` header with the request's own origin, so the public URL must be applied to the request before it runs).
- Keycloak 26.8's exact logout behaviour without `id_token_hint` and the name of the mapper option are from memory of earlier 26.x versions. The how-to must be checked against the running Keycloak.
