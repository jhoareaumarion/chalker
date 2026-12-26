# The backups that the app makes on its own

Facts about the daily backups of the Android app (#1093, ADR [0066](../explanation/adr/0066-local-first-app.md)). What is in a file, and the recovery key: [The file of a backup](backup-file.md). `Backups.java` says what a backup is and when there is one, `BackupWorker.java` when Android runs it, `BackupPhone.java` what it takes from the phone.

## When one is made

| What | When | Limits |
| --- | --- | --- |
| `backup-night` | every day, between 3:00 and 4:00 on the clock of the phone | only with a network; Android may delay it |
| `backup-soon` | after a failure that may pass by itself, and when the app opens more than 26 hours after the last night that went well | only with a network; tried 4 times, 30 minutes then 1 hour, 2 hours apart, then left to the night |
| `backup-now` | « Sauvegarder maintenant », the end of the first set-up, a sign-in after a pause | none: without a network it says so at once |

- They are works of WorkManager, which keeps them over a restart of the phone and an update of the app. The app plans the night again each time it opens and after each run, so that a clock that moved does not shift it for long. Android counts the time that passes, not the clock: a night planned with a wrong clock keeps its delay until the app opens. One planned more than 26 hours ahead is cancelled first, since WorkManager never plans before the last time that it planned.
- **Nothing changed, nothing sent.** The app compares a mark: for each table that is followed ([data model](data-model.md)), how many rows there are and the sum of their `changed_at`, and the same of the deletions, then when the athlete switched from the site to the app: the switch makes one more backup leave by itself. The movements of the catalogue do not count. « Sauvegarder maintenant » always makes one. Each one begins by asking the homelab for its list, and a night without a change stops there; that also keeps the sign-in, which ends after 30 days without use.
- **What the last one held.** The state that the page reads gives this mark with the last backup, when this phone made it: the switch from the site to the app names a backup only when the logbook still has the same mark at that moment (`src/switch/switching.ts`). After a restore, or with a backup made by another phone, there is none, and another backup is made first.
- **One account.** They go to the account that turned them on, and to no other: the logbook of one athlete never pushes out the backups of another who signs in on the same phone, nor erases them. To change account, turn them off, then on.
- **One phone.** Only the phone whose backup is the newest one of the homelab sends: see [Two phones](#two-phones).
- **One at a time.** The one that waits makes nothing when the one before it began after it was asked for.

## Two phones

The homelab keeps the newest backup of each of the last 7 days and of the last 4 weeks, whichever phone it is from. An old phone left in a drawer would then push out the backups of the one in use within days. So:

- A phone sends only when the newest backup of the homelab is the one that it knows: its own last one, or the newest that was there when it restored one. Otherwise it sends nothing and pauses (`other-phone`), « Sauvegarder maintenant » included. An empty list is not another phone.
- A backup that arrived but whose confirmation was lost is recognised as its own by its SHA-256.
- A paused phone says so in Profil, on the page of the backups and, after 7 days, on Accueil. Only « Sauvegarder ce téléphone » makes it send again, after a question that says that the other phone will stop. The other one then pauses in the same way.
- After a restore the phone sends nothing until something changes. The older phone pauses from that first backup on.
- What is only on the older phone stays there, whole. Two logbooks are never merged.
- A phone whose backups were on before this rule existed takes its place at its next backup, without a pause.

## Restoring one

`src/restore/restoring.ts` does it for a file wherever it comes from; `restore.ts` gives it those of the homelab. Until the last step nothing of the phone changes, and that step is one transaction: the logbook is whole before or whole after, even when the app is killed. `src/files/source.ts` gives it [a file of the athlete's own](backup-file.md#a-file-of-the-athletes-own): step 1 downloads nothing, and there is no step 5.

1. The file is downloaded to `no_backup/chalker.received`, and its size and SHA-256 are compared with those of the list. Another key is then tried on the same file.
2. It is decrypted into the database `chalker-restored`, checked and migrated ([The file of a backup](backup-file.md)). The catalogue of this version of the app is added.
3. Over a logbook, the app says what is on the phone and not in the backup, and waits. It compares the rows by id and by the time of their last change; the date of the server proves nothing. A correction made with a clock that was behind is not seen.
4. `Database.replaceWith` puts it in place, and deletes the database aside and the copy from before a migration, which is of the former logbook.
   What was open of the former logbook closes, as after a copy of the site (`closeFormer` in `src/logbook.ts`): a run with its notification and its sounds, a session half typed. Neither writes anything in the new one.
5. The backups go on for the account that is signed in. A phone whose own key has made backups keeps it, since nothing else may open them; otherwise the key that opened the backup becomes that of the phone. If this fails, the logbook stays restored and the last screen says that they did not start again.

From just before step 4 to the end of step 5 no backup is made, and one under way stops. When the backups are on, the phone notes that a restore is going on (`restoring`): if the app is killed there, the next opening or the next night sees by the mark on which side of step 4 it was, and goes on from there. On a new phone, killed between the two, the logbook is restored and the backups are off.

A phone whose backups are on tries its own key first, without showing it. What an interrupted restore leaves aside is deleted at the next opening of the app or the next restore.

| Code of `receive` | When |
| --- | --- |
| `offline`, `signed-out`, `refused`, `unavailable`, `cut`, `no-room` | as for a backup |
| `gone` | newer ones took its place |
| `damaged` | whole, but not with the SHA-256 of the list |

## What Android does to them

From Google's pages on [power restrictions](https://developer.android.com/topic/performance/power/power-details) and WorkManager, read in December 2026.

- With the phone idle, works wait for a maintenance window, further and further apart. A phone that charges at night has no such delay.
- An app that is seldom opened gets less: 10 minutes of work a day for the bucket « rare » and once a day for « restricted », where the network may be missing altogether. Opening the app puts an end to it.
- A run is stopped after 10 minutes. It starts again from the beginning: an upload does not resume.
- « Forcer l’arrêt » in the settings of Android stops every work until the app is opened again. Some makers do the same to apps that are swept away.
- The app asks for no exemption: after 7 days, Accueil warns.

## One backup

1. The mark is read. Without an athlete, there is nothing to back up.
2. The database is copied to `chalker-sendingSQLite.db`: by the page when it is on screen and listens, so that its writes wait; otherwise by a connection of its own, with SQLCipher, the library of the plugin. Two SQLite libraries on one file, in one process, would undo each other's locks.
3. The copy is checked (`quick_check`), sealed into `chalker.sending`, and deleted.
4. The file is sent in pieces to `POST /api/v1/backups`, with its SHA-256, then deleted.
5. It counts as made only when the homelab answers 201 with the same size and the same SHA-256. Until then the former one stays the last one.

## Why one is not made

The codes of `BackupProblem` (`src/backup/phone.ts`). Those marked are tried again soon; every night tries again whatever the code.

| Code | When | Soon |
| --- | --- | --- |
| `offline` | no network, or nothing leaves for 30 seconds | yes |
| `signed-out` | nobody is signed in, or the sign-in has ended | no |
| `refused` | the account is not in the group, or has never opened the site | no |
| `other-account` | another account than the one that turned them on is signed in | no |
| `other-phone` | the newest backup of the homelab is from another phone | no |
| `unavailable` | the homelab answers something else, or the backups are not set up there | yes |
| `cut` | the upload did not arrive whole (408, 422), or Android stopped it | yes |
| `full` | the share of the athlete is full (409) | no |
| `too-large` | the file is larger than the homelab accepts (413) | no |
| `no-room` | the storage of the phone is full | yes |
| `no-key` | the Android Keystore lost what protects the recovery key | no |
| `failed` | anything else, a copy that is damaged for example | yes |

## « Aucune depuis 7 jours »

All three: more than 7 days since the last backup that the homelab confirmed, or since they were turned on; something changed since; and that change was first seen more than a day ago. The third one leaves its night to the first entry after a break.

## The recovery key on the phone

- In the file `chalker-recovery-key` of the no-backup folder, encrypted by a key of the Android Keystore that asks for no unlocking, since the phone is locked at night. It stays when the backups are turned off: the same key as long as the app is installed.
- Once it has made a backup, showing it asks Android to unlock the phone: finger, face or code. A phone without any lock shows it.
- While a key is shown or typed, Android takes no picture of the window (`FLAG_SECURE`: screenshots, recent apps, screen sharing), and the keyboard is asked not to learn (`IME_FLAG_NO_PERSONALIZED_LEARNING`). The page that shows it again closes when the app goes behind.
- « Copier » marks it as a secret (`EXTRA_IS_SENSITIVE`): Android does not preview it. Android has no way of forbidding a keyboard or a maker to share the clipboard with other devices, nor to a keyboard to ignore the marks.
- « Fichier » writes it where the athlete says, the only thing in the file.
- When the Keystore loses its key, the backups pause until the athlete types the recovery key again. Turning the backups off then on gives a new one; the former backups keep the former key.

## When everything is erased

« Effacer mes données » stops the works first, and waits for a backup under way to end. With « Effacer aussi tes sauvegardes », the homelab then deletes those it has; when it cannot, nothing is erased and the backups go on. After the data, the recovery key goes, with its key of the Keystore and what the app knew of its backups; then the sign-in.

## Measures

On an emulator with Android 16, December 2026, against a real server on the same machine: under a second for an empty logbook with the app closed, 3 seconds for a database of 63 MB, 5 seconds for 105 MB.

## What it keeps on the phone

| Where | What |
| --- | --- |
| `shared_prefs/chalker-backups.xml` | whether they are on, the last one that was confirmed, the last failure, the mark. Never the key |
| `no_backup/chalker-recovery-key`, and its key in the Android Keystore | the recovery key |
| `no_backup/chalker.sending`, `databases/chalker-sendingSQLite.db` | the file and the copy, while a backup is made |
| `no_backup/chalker.received`, `databases/chalker-restoredSQLite.db` | the file and what it holds, during a restore |
| `no_backup/androidx.work.workdb` | what WorkManager planned |
| `localStorage`, `backup-warning-put-off` | the day of the last « Plus tard » |
| `localStorage`, `site-switch-asked` | the backups that this phone has asked the site to switch with. A switch made with one of them is its own, even when the answer came after a new copy |
| `localStorage`, `switch-offer-put-off` | the day of « Plus tard » on the offer to leave the site |
| `localStorage`, `site-deletion-seen`, `site-switch-undone-seen` | what Accueil has said once of the site |
| `localStorage`, `site-of-the-logbook` | what the site last said of where the logbook is, and to which account. « Effacer mes données » removes it, and those of the three rows above |

## Permissions

`ACCESS_NETWORK_STATE`, `WAKE_LOCK` and `RECEIVE_BOOT_COMPLETED` for WorkManager, `USE_BIOMETRIC` and `USE_FINGERPRINT` for the unlocking. Android asks the athlete for none of them. `.github/scripts/app_package.py` holds the list.
