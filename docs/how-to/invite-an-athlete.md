# Invite an athlete

An athlete is a member of the Keycloak organization `chalker` ([ADR 0051](../explanation/adr/0051-access-by-keycloak-organization.md)). The operator sends an invitation by email; the link works once and expires.

You need the Keycloak admin console, which is reachable from the home network or the VPN only, a phone included. The organization is set up once: see [Set up the Keycloak client](set-up-keycloak-client.md).

## Someone without an account

1. In the realm, open **Organizations → chalker → Members → Invitations**.
2. **Invite member → Invite new user**, enter their email address, **Send**.
3. They open the link in the email (it may be in the spam folder), keep the invited address and choose a username and a password. They land on Chalker.

The invitation is **Pending** in that tab until it is used. Resend or delete it from its menu.

How long the link works is **Realm settings → Tokens → Default Admin-Initiated Action Lifespan**. The setting also applies to the password reset emails an administrator sends.

## Someone who already has an account in the realm

**Organizations → chalker → Members → Members → Add member**, select them, **Add**. No email is needed: they sign in to Chalker as usual.

## Remove an athlete

Remove them from the organization, in the same list.

- **Someone who created their account from an invitation loses that Keycloak account**, so their access to the other applications too. The **Membership type** column shows them as managed. Someone added with an existing account (unmanaged) keeps it.
- An open session keeps working until it expires (`Chalker__Auth__SessionLifetime`). To shut them out at once, also delete their rows of `auth_sessions`.
- Their training data stays in the database. To erase it, they use « Réinitialiser mon compte » in their profile before you remove them.

## If it does not work

| What happens | What to check |
| --- | --- |
| The email does not arrive | The spam folder, then the mail relay: `kubectl logs -n smtp deployment/smtp` shows `status=sent` once the provider has accepted it. |
| They land on their Keycloak account page | The organization's **Redirect URL** must be Chalker's public URL. |
| They get "Tu n'as pas accès à Chalker" | They must be in the organization's members, and the client scope `organization` must be a default scope of the client. |
