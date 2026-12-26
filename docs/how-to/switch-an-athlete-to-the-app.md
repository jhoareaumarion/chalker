# Switch an athlete from the site to the app

The athlete switches by themselves, from the app ([the switch](../reference/switch-to-the-app.md), ADR [0066](../explanation/adr/0066-local-first-app.md) section 5). The operator does what comes before and after, and what can go wrong: invite them, agree on a date with whoever stays on the site, undo a switch, and delete what the site has. Nothing of this is on a page: it is the command `switch`, run in the pod.

```bash
kubectl -n chalker exec deployment/chalker -- dotnet Chalker.Web.dll switch list
```

It prints one line per athlete: their identifier, their name, and where their logbook is. Nothing of their training is read. The other verbs take the identifier of that line. Each one prints what it did, or « Nothing changed » and why; the exit code is then 1.

| Command | What it changes | What the athlete sees |
| --- | --- | --- |
| `switch invite <id>` | `app_invited_at`; their « Plus tard » start again from zero | on an Android phone, a message on Accueil and a row in Profil lead to « Installer l’appli ». « Plus tard » hides the message for 14 days, and for good the third time; the row stays |
| `switch agree <id> 2027-02-15` | `read_only_from`; a new date takes the place of the former one | on an Android phone, Accueil announces the day 30 days before, then 7. From midnight that day where they are, the site is read only, on every device. Nothing is deleted |
| `switch agree <id> none` | clears that date | the site takes their changes again |
| `switch undo <id>` | clears the switch and its deletion, and keeps when both happened | the site takes their changes again, and Accueil says it once, on every device |
| `switch delete <id>` | nothing: it says what would go | nothing |
| `switch delete <id> for-good` | **deletes their logbook from the site, for good** | they are signed out; once signed in again, « Ton carnet n’est plus ici ». The app goes on as before |

After each one, check with `switch list`.

An iPhone or a computer says nothing of the app nor of the day to come: tell them yourself. An invitation is no longer shown once a day is agreed.

## Before the first invitation

**The setting stays unset for now**: it waits for the owner's own switch and for the first invited athlete.

Set `Chalker__AndroidApp__Url` to the address that opens Chalker in the Play Store for a tester: in the Play Console, Test and release > Testing > Internal testing > Testers, « Copy link ». Add the Google account of the athlete to the list of testers first: for anyone else the link answers that the app is not available.

**The setting also changes the first sign-in of any new member on an Android phone**, invited to the app or not: it shows « Bienvenue sur Chalker », with Google Play or « Continuer sur le site », and creates nothing before that choice. So set it only once the app can open a new logbook (#1142). Without it, the site never speaks of the app, whatever `switch invite` recorded.

## What each state allows

| | A date was agreed | They switched |
| --- | --- | --- |
| Read every page | yes | yes, until the deletion |
| Change the logbook or the settings, connect an app | no | no |
| Reset the account, disconnect Polar or Withings | yes | no: the logbook is in the app, and a reset would erase its backups |
| Reminders, notices | none | none |
| Nights, workouts and weigh-ins received by the site | go on | stop: the phone reads them |
| The app: backups, relay, `/me` | yes | yes |

## Undo a switch

Ask first what they noted in the app since the switch: it is not on the site, and an undo does not bring it. It stays in their phone and in its backups.

`undo` is refused when they have not switched, when the site has already deleted their logbook, and when it never had one. After the deletion, only a [restored dump](restore-the-database.md) holds it.

## Delete what the site has

Nothing is deleted by itself: each deletion is this command, for one athlete. **It cannot be undone.** Only a [restored dump](restore-the-database.md) of the last 14 days still has the logbook.

The privacy page says what goes and what stays (« Après ton passage du site à l'appli »): a change here changes it too.

Not while a release is being deployed either: the former one may still be reading a watch, without the check that stops it.

1. `switch list`: they are « in the app », and the day « deletion from » has come.
2. Ask the athlete whether the app has everything, and whether they still have their recovery key. The server cannot open their backups: it knows that one is whole, not what it holds, nor which of their phones sent it.
3. `switch delete <id>` changes nothing. It prints how many rows of each table would go, whether they have a user in Open Wearables, and **the date and the size of the backup it relies on**. Is it recent, and about the size of the others?
4. `switch delete <id> for-good`.
5. `switch list` says « deleted on ».

It is refused, and nothing changes:

| Answer | What to do |
| --- | --- |
| `they have not switched`, `the site never had a logbook of theirs`, `the site has deleted their logbook already` | nothing |
| `their logbook may be deleted from <day> on, not before` | wait |
| `no whole backup received since their switch is on the volume` | ask them to make a backup in the app |
| `their backups cannot be read` | look at the volume first |
| `Open Wearables did not delete their user` | look at Open Wearables, then the same command again |
| `rows would be left in <tables>` | a bug: open an issue |

`The end is not confirmed`: Open Wearables has deleted their user, and the database did not confirm. `switch list`, then the same command again unless it says « deleted on ». Do not undo the switch in between: the site would still name a user that Open Wearables no longer has.

What stays:

- their row, with their name, the dates of their sign-ins and of the switch, and their time zone; their account in Keycloak; the encrypted backups of their phone;
- the movements they added, in the shared catalogue, without their name; their bug reports on GitHub;
- the dumps of both databases, for 14 days, and the technical logs, as long. **After a restore from one of them, run `switch list` and delete again.**

A job that deletes by itself is not built. It would need the same checks, a message to the athlete and to the operator, and a limit to one athlete at a time.

## Roll back a release

The columns come with the migration `20261226100658_SwitchToTheApp`, which only adds. An earlier release runs on this database, but does not read them: **the site would take the changes of someone who switched**, and send them reminders again. So go back to an earlier release only while `switch list` shows everyone « on the site » without a date. After that, correct forward.
