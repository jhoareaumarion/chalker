# The file of a backup

What the Android app makes of the athlete's data before it leaves the phone (#1091, ADR [0067](../explanation/adr/0067-encrypted-backups.md)): one file, that only the recovery key opens. `BackupFile.java` writes and reads it, and `app/tests/backup/node-files.ts` does the same without Android nor its library. The homelab keeps it as it is ([configuration](configuration.md)), and the athlete can keep one themselves: see [A file of the athlete's own](#a-file-of-the-athletes-own).

A format that was published never changes and stays readable: `app/tests/backup/published/` holds one file of each. Another way of doing is another format, with its own number.

## The recovery key

24 characters, shown in six groups of four: `7Q4M X2KD 9TRP 0AHW 6BVN 3CE2` (made up).

- The characters are `0123456789ABCDEFGHJKMNPQRSTVWXYZ`: no I, L, O or U. A typed O is read 0, a typed I or L is read 1; capitals, spaces and dashes do not count.
- The first 23 are random, 5 bits each: **115 bits**.
- The last one is worked out from them. It shows any single wrong character and any two that changed places, and 31 out of 32 other mistakes, before any file is read. Each character is its place in the list above, a number from 0 to 31; from `sum = 0`, for each of the 23, `sum = (sum xor value) × 2`, then `xor 37` when it is over 31; the last sum is the last character.

The app and the format take the 24 characters without spaces, in capitals.

## Format 1

Numbers are unsigned and big-endian.

| Bytes | Content |
| --- | --- |
| 0–7 | `Chalker` and a zero byte |
| 8–11 | the format, 1. What follows is that of this format only |
| 12–15 | the version of the database, its `user_version` |
| 16–31 | a salt, random for each file |
| 32–47 | the check of the key |
| 48–51 | the CRC-32 of bytes 0 to 47 |
| 52– | the database, compressed (zlib), then encrypted |

- **Keys.** HKDF-SHA-256 of the 24 characters in ASCII, with the salt and the info `chalker-backup-1`, gives 48 bytes: 32 for the encryption, then the 16 of the check.
- **Encryption.** [AES-GCM-HKDF streaming](https://developers.google.com/tink/streaming-aead/aes_gcm_hkdf_streaming) of Google Tink, « AES256_GCM_HKDF_1MB »: a derived key of 32 bytes, SHA-256, segments of 1 MiB. Its associated data is the whole header, bytes 0 to 51, which cannot be changed without the file being refused. The segments are numbered and the last one is marked: none can be taken away, added or moved.
- **What can be seen without the key**: the format, the version of the database and the size.

## Why a file is not opened

Nothing is kept of a file that is refused.

| `BackupError.problem` | When |
| --- | --- |
| `not-a-backup` | it does not start with `Chalker` and a zero byte |
| `newer` | its format is later than what the app knows, or its header is whole and names a later version of the database: the app has to be updated. The key is not looked at |
| `damaged` | the header is cut, or its CRC-32 is wrong; or, with the right key, the rest is not authentic, is cut or is longer |
| `wrong-key` | the header is whole, and its check is not that of the key |

An older version of the database goes through the migrations of the app, as the database in use does. At any version, the triggers are made again and the foreign keys checked.

## A file of the athlete's own

« Fichier protégé », in Profil (#1095): the same file, made with the key of the phone and saved where Android's own window says, as `chalker-<day>.sauvegarde`. A phone that never made a backup first gets its key, which the athlete keeps and types two groups of; the backups stay off. « Restaurer depuis un fichier » reads it, without an account. [What is not protected](readable-copy.md) is another file.

`LogbookFiles.java` does what touches the files, with no permission of Android:

- **Saving.** The window makes an empty document. The backup is made in `no_backup/chalker.backup`, copied there, synced, then read back: only the same bytes are announced as saved. Otherwise the document is deleted, when its application allows it, and `chalker.backup` is deleted in every case, or when the app opens again.
- **A file that is replaced.** In Android's window the athlete can choose a file that is already there. It keeps its content until the app opens it for writing, once what goes in it is made: before that, a failure or a stopped app leaves it as it was, and the app deletes only a document that it reads as empty. From the opening on, the former content is gone: a save that fails then deletes the document, and an app stopped then leaves a partial one. The same holds for the readable copy.
- **Restoring.** A file that does not start as a backup is refused before anything is copied. It is then copied to `no_backup/chalker.received` and goes the way of a downloaded one ([Restoring one](backups-of-the-app.md#restoring-one)), except that the backups of the phone stay as they are: off or on, with the same key.
- **An app stopped in the middle** leaves the logbook whole. A document that was half written may stay where the athlete put it: it was never announced, and restoring it says that it is damaged.

## What it does not promise

- **These answers are for accidents.** The server cannot read a file, nor make one that opens. It can damage one so that the right key looks wrong, or that the app looks too old: a screen never tells the athlete to throw their key away.
- **The date is not in the file.** A server that lies could give an old backup as the newest one. What tells the athlete how far a backup goes is its content, once opened.
- **A backup opens with the key it was made with, for good.** The key also opens what was deleted from the phone since, in the backups that still have it.
