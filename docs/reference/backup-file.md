# The file of a backup

What the Android app makes of the athlete's data before it leaves the phone (#1091, ADR [0067](../explanation/adr/0067-encrypted-backups.md)): one file, that only the recovery key opens. `BackupFile.java` writes and reads it, and `app/tests/backup/node-files.ts` does the same without Android nor its library. The homelab keeps it as it is ([configuration](configuration.md)).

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

Checked in this order; the first that is true is the answer. Nothing is kept of a file that is refused.

| `BackupError.problem` | When |
| --- | --- |
| `not-a-backup` | it does not start with `Chalker` and a zero byte |
| `newer` | its format or its version of the database is later than what the app knows: the app has to be updated |
| `damaged` | the header is cut or its CRC-32 is wrong; or, with the right key, the rest is not authentic, is cut or is longer |
| `wrong-key` | the check is not that of the key |

An older version of the database goes through the migrations of the app, as the database in use does.
