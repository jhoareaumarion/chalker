# Switch an athlete from the site to the app

The athlete switches by themselves, from the app ([the switch](../reference/switch-to-the-app.md), ADR [0066](../explanation/adr/0066-local-first-app.md) section 5). The operator does what comes before and what can go wrong: invite them, agree on a date with whoever stays on the site, and undo a switch. Nothing of this is on a page: it is the command `switch`, run in the pod.

```bash
kubectl -n chalker exec deployment/chalker -- dotnet Chalker.Web.dll switch list
```

It prints one line per athlete: their identifier, their name, and where their logbook is. Nothing of their training is read. The other verbs take the identifier of that line. Each one prints what it did, or « Nothing changed » and why; the exit code is then 1.

| Command | What it changes | What the athlete sees |
| --- | --- | --- |
| `switch invite <id>` | `app_invited_at`; their « Plus tard » start again from zero | nothing yet: the messages that speak of the app are to come (#1139) |
| `switch agree <id> 2027-02-15` | `read_only_from`; a new date takes the place of the former one | from midnight that day where they are, the site is read only. Nothing is deleted |
| `switch agree <id> none` | clears that date | the site takes their changes again |
| `switch undo <id>` | clears the switch and its deletion, and keeps when both happened | the site takes their changes again |

After each one, check with `switch list`.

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

## Roll back a release

The columns come with the migration `20261226100658_SwitchToTheApp`, which only adds. An earlier release runs on this database, but does not read them: **the site would take the changes of someone who switched**, and send them reminders again. So go back to an earlier release only while `switch list` shows everyone « on the site » without a date. After that, correct forward.
