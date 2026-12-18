# 0051. Access is membership of a Keycloak organization

- Status: accepted by the owner on 2026-12-18
- Date: 2026-12-18
- Issues: #19
- Supersedes: in [0004](0004-oidc-server-side-session-and-group-gate.md), the Keycloak group as the condition of access; and in [0042](0042-sign-in-lasts-30-days.md), how the operator removes an athlete

## Context

The owner wants to invite a friend with a link that works once and expires, and that lets them create their own account. Keycloak offers this for an organization: the invitation opens the sign-up form even though public registration is off in the realm, and the new account becomes a member. It does not put the account in a realm group, which is what ADR 0004 checks. The realm is shared with the other applications of the homelab.

## Decision

**A member of the Keycloak organization `chalker` is an athlete.** The organization replaces the group `chalker-users`. The operator invites from the Keycloak admin console ([how-to](../../how-to/invite-an-athlete.md)); Chalker has no screen for it.

**Only the configuration changes.** Keycloak lists the aliases of the user's organizations in the claim `organization`, which Chalker reads as it read `groups`: `Chalker__Auth__GroupClaim` is `organization` and `Chalker__Auth__RequiredGroup` is `chalker`. The names and defaults of the two settings stay, so a Keycloak set up with a group still works. The client needs the client scope `organization` as a default scope, because Chalker does not ask for it.

The rest of 0004 stands: the check is made at sign-in only, and a signed-in user who is not a member gets the 403 page and no athlete.

## Alternatives considered

- **Keep the group and make it a default group of the realm.** An invited account would get in, but so would every account created for another application.
- **Keep the group and add each new account to it by hand.** The friend meets the 403 page until the operator does it.
- **Create the account, then send a link to set the password.** Works with the group, but the operator fills in the account instead of the friend.
- **Invitations made by Chalker.** Chalker, which is exposed to the internet, would hold the right to create accounts in a realm shared with other applications, and would need a role that can invite.

## Consequences

- Keycloak must be able to send mail: it goes through the relay of `homelab-kubernetes-apps` (`apps/smtp`). An invitation is tied to one email address.
- Removing from the organization someone who joined by creating an account from an invitation also deletes their Keycloak account. A user who already had an account keeps it. Their athlete stays in Chalker's database in both cases; an account created again has a new `sub`, so a new athlete.
- Removal still takes effect at the next sign-in, within 30 days as deployed (0042).
- A user who belongs to several organizations is asked by Keycloak to choose one when signing in. There is only one today.
- With an organization in the realm, Keycloak may ask for the username and the password on two pages, for every application of the realm.
- Going back means setting the two settings back and putting every athlete in a group again.
