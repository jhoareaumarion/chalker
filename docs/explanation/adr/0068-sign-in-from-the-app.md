# 0068. The app signs in through the browser, in native code, and comes back by its own scheme

- Status: accepted by the owner on 2026-12-24, with the password asked at every sign-in (decision 8), and the risk of a hostile application until the Play account exists; decision 9 amended by [0069](0069-relay-for-polar-and-withings.md) on 2026-12-25 (the app also calls the servers of Polar and Withings)
- Date: 2026-12-24
- Issues: #1088, epic #1083
- Completes [0066](0066-local-first-app.md), section 3; access stays that of [0051](0051-access-by-keycloak-organization.md)

## Context

The app needs an account of Keycloak to bring the logbook from the site and to back up, and for nothing else. An application on a phone cannot keep a secret, and any other application on the phone may try to pass for it. The tokens open the whole logbook on the server, for as long as a sign-in lasts: 30 days without use.

## Decision

1. **Authorization code with PKCE (S256), in the browser of the phone**, as RFC 8252 asks: an Auth Tab, or a Custom Tab where the browser has none. Never in a web view, where the app could read the password. `state`, `nonce` and the proof are made for each sign-in, and used once.
2. **The return address is `eu.hoareaumarion.chalker:/signin`**, a scheme made from the application id.
3. **The tokens never reach the page.** `Homelab.java` signs in, renews and calls Chalker; the page asks for an address under `/api/v1` and receives the answer. The token goes to that one server and follows no redirect. The policy of the page lets it call nothing by itself; decision 9 bounds what it can ask of a plugin.
4. **Only the refresh token is kept**, with the address of the account, in a file that Android never backs up, encrypted by a key of the Android Keystore through Tink, as in [0067](0067-encrypted-backups.md). The access token stays in memory. If the phone loses the key, the athlete signs in again; the logbook is not concerned.
5. **`offline_access`**, so that a backup made at night needs no sign-in.
6. **Signing out** forgets the tokens and their key first, then ends the session at Keycloak with a request that needs no page. Without a network that request is lost, not kept for later: keeping it would mean keeping the token. When the phone cannot remove what it keeps, the sign-out fails, and the app says so. Erasing everything (#1112) signs out as well, once the data is erased.
7. **The clock of the phone is not used.** The life of a token is counted from when it was received, by a time that only goes forward, and a 401 renews it once more. The ID token comes straight from Keycloak over TLS; the nonce says that it is not an old one.
8. **Keycloak asks for the password at every sign-in of this client**, by a flow of its own without the step « Cookie » ([how-to](../../how-to/let-the-app-sign-in.md)). Otherwise a hostile application would get, from a session left in the browser and without a word, a token that reads the whole logbook and lasts as long as it is used. `prompt=login` in our request does not do this: the other application would not send it.
9. **The app trusts two servers, Keycloak and Chalker, whatever asks.** `network_security_config.xml` trusts no authority for any other name, and allows no request without encryption. It holds for our code, for libraries and for the page through a plugin: `getFromHTTPRequest` of the SQLite plugin opens any address it is given. `CapacitorHttp` and `CapacitorCookies`, there by default, are disabled besides. CI refuses an APK without this configuration (`app_package.py`).

What the page can still reach, if a library in it turned hostile: Chalker with the token, by reading `/api/v1` through `Homelab.java`; those two servers without it, by the SQLite plugin; and the browser, which any application can open on an address. Another server cannot be sent a request, but it sees a connection being tried, and the name it was asked under.

### The return address

| | A scheme of the app | An `https` address of the site (App Link) |
| --- | --- | --- |
| Another application takes the answer | Possible, on a browser without Auth Tab. It gets a code that is worth nothing without the proof, which never leaves the app | Not possible once Android has verified the link |
| Another application starts a sign-in of its own in Chalker's name | Possible, if the athlete installed it. It would show the sign-in page, or, for somebody already signed in in the browser, only pass through it, unless Keycloak is told to ask (decision 8) | Not possible |
| Needs | Nothing | A file served by the site with the fingerprint of the key that signs the app: that key changes with the Play account (#1069), and « Chalker test » has a new one at each build |
| When it does not work | | The browser opens the address on the site, with the code in it, and the sign-in is lost |

RFC 8252 (7.2) prefers the second where it is possible. It is not today, for want of a lasting key. The remaining risk, a hostile application made against Chalker and installed by one of its few athletes, is accepted meanwhile: it would have to show the real sign-in page and be given the password. Keycloak accepts several addresses for a client, so moving later breaks no app already installed; the scheme must then be removed from the client, or the risk stays. **To look at again when the Play account exists.**

### No library for OAuth

`androidx.browser`, by Google, opens the page and brings the answer back. AppAuth, the usual library, had its last release in December 2021. It knows no Auth Tab, refuses to sign in when the clock of the phone is more than 10 minutes wrong, and leaves the storage and the calls to us. What remains is two requests and a few comparisons, tested against a server of the tests; the cryptography is that of Java and of Tink.

The plugins of Capacitor for OAuth give the tokens to the page: decision 3 excludes them.

## Alternatives considered

- **The cookie of the site.** It opens every page, and the app would have to read it from a web view.
- **Always asking for the password** (`prompt=login`). Only « Utiliser un autre compte » sends it. Decision 8 asks for the password at the server, for every application that uses this client.
- **« Consent required » on the client.** Keycloak remembers a consent already given, so the hostile application would pass too.
- **Tokens in the database.** They would leave in the backups.
- **A lock on the token by finger or code.** The backup at night could not use it.

## Consequences

- The app asks for the permission `INTERNET`, which Android grants without a question.
- Signing out of the app may also end the session of the site at Keycloak, when both were opened in the same browser.
- The realm and the address of the site are in the app: another server needs another version.
- With another account signed in on the site in the same browser, Keycloak refuses the sign-in until that session is closed.
- Coming back to Chalker by its icon, not by the list of the recent applications, closes the sign-in page: the athlete starts it again.
