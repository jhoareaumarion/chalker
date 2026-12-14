# Use Chalker without a network

For athletes and the operator: how to install the app, what works offline, and what to check on a phone. The design is [ADR 0025](../explanation/adr/0025-offline-mode.md).

## Install and prepare the phone

1. Open Chalker in Chrome on Android and sign in.
2. In the browser menu, choose « Installer l'application ».
3. Open the installed app once **with** a network and leave it on screen for a minute: the pages are copied while it is open.

Copies are refreshed as the app is used. A bar « Hors ligne · Données du … » says from when the pages shown are.

## What works without a network

| Works | Needs the network |
| --- | --- |
| Reading the home page, sessions of the last 3 months, PRs, lifts and skills | Older sessions |
| Writing a session, adding a movement the catalogue lacks | Replacing a movement of a line, proposing a Renfo session |
| Correcting and deleting sessions of the last 3 months, records and skill achievements | Adding a lift from the lift screens |
| Recording a max, marking a skill | Removing a skill level with the slider (use « Retirer ») |
| Running a planned session of the day | Signing in and out, profile, bug reports |

## What happens to what you enter

It waits on the phone, listed with « Non envoyée », and is sent when the app is open and the server answers. Nothing is sent while the app is closed. A new session being typed is also kept until it is saved.

`/outbox` (« Voir » on the bar) lists what waits:

- « Reconnecte-toi »: the sign-in has ended. Sign in; the entries are then sent.
- « Refusée par le serveur »: the server's messages say why. « Corriger » opens the form as typed.
- « Modifiée entre-temps »: the entry changed on the server since the phone copied it. « Garder la mienne » overwrites it, « Supprimer » drops what waits and keeps the saved one.
- « Supprimée entre-temps »: « Recréer » saves it as a new entry.

Signing out erases everything kept on the phone, after a warning if something was not sent.

## Browsers

| Browser | State |
| --- | --- |
| Chromium (automated tests, phone-sized window) | works |
| Chrome on Android, installed app | to be verified on a phone |
| Brave on Android | only creates a shortcut, not an installed app; offline use to be verified |
| Safari on iOS | not targeted, not verified |

## Check on a real phone

Automated tests cut the network of a desktop browser. These remain to be checked on the operator's phone (#201):

- [ ] Installed app, airplane mode: open it, read a session, write one, record a max, mark a skill, correct and delete an entry.
- [ ] Network back: everything is sent once, and nothing is twice in the lists.
- [ ] Weak network (one bar, or the gym's basement): pages open within a few seconds and saving does not hang.
- [ ] Close the app in the middle of writing a session, restart the phone, reopen: the entry is still there.
- [ ] With entries waiting, update Chalker to a new release, reopen: they are still there and are sent.
- [ ] With entries waiting, wait for the sign-in to expire, then sign in again: they are sent.
