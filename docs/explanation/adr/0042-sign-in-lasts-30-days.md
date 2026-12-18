# 0042. A sign-in lasts 30 days as deployed

- Status: accepted by the owner on 2026-12-15; how the operator removes an athlete is superseded by [0051](0051-access-by-keycloak-organization.md) (an organization instead of a group)
- Date: 2026-12-15
- Issues: #17, #19
- Supersedes: in [0004](0004-oidc-server-side-session-and-group-gate.md), the 24-hour lifetime and "removal from the group takes effect within 24 hours"

## Context

ADR 0004 gives a sign-in an absolute lifetime of 24 hours, and draws from it that removing an athlete from the Keycloak group takes effect within 24 hours, as #19 asks. The lifetime became a setting, `Chalker__Auth__SessionLifetime`, default 24 hours, and the deployment sets it to 30 days (`homelab-kubernetes-apps`, `apps/chalker/cm.yaml`, 2026-12-07), so that athletes are not sent to Keycloak every day and an offline entry ([0025](0025-offline-mode.md)) rarely waits for a new sign-in. No ADR recorded that change. On 2026-12-15 the owner kept 30 days.

## Decision

**The lifetime is a setting, 24 hours by default, 30 days as deployed.** It stays absolute: no sliding renewal, counted from the sign-in. The rest of 0004 is unchanged: the ticket in `auth_sessions`, the cookie, the group checked at sign-in only.

**Removal from the group takes effect at the next sign-in, so within 30 days.** This replaces the 24 hours of #19. To shut out an athlete at once, the operator removes them from the group and deletes their rows of `auth_sessions`.

## Alternatives considered

- **Back to 24 hours.** Meets #19 as written, but a daily sign-in in a gym, and an outbox that often waits for one.
- **A sliding lifetime with a shorter idle limit.** Signs an active athlete out less often, but a stolen cookie in use never expires.
- **Checking the group on every request or every day.** Needs refresh tokens or a call to Keycloak, which 0004 rejected.

## Consequences

- A stolen cookie works up to 30 days, or until sign-out deletes its row.
- The table `auth_sessions` holds up to 30 days of rows; expired ones are still deleted at sign-in.
- A device keeps receiving push notifications ([0027](0027-push-notifications.md)) as long as before: until sign-out or turning them off.
- Where 0002, 0004 and 0012 speak of a 24-hour session, read the configured lifetime.
