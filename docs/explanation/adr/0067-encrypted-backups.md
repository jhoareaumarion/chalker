# 0067. A backup is encrypted on the phone with Tink, in native code, and its key kept in the Android Keystore

- Status: accepted by the owner on 2026-12-24, the key of #1093 included
- Date: 2026-12-24
- Issues: #1091, epic #1083
- Completes [0066](0066-local-first-app.md), section 4

## Context

A backup leaves the phone and stays for years on a server that must not read it (0066). A file of it may be opened long after it was made, by another version of the app, and one day by something else than Android. A backup is also made every day with the app closed (#1093), where there is no page to run TypeScript in.

## Decision

1. **The file is made and read in Java, by `BackupFile.java`**, from file to file, in pieces of 1 MiB at most. The memory it takes does not grow with the history, no byte of it goes through the page, and it works with the app closed.
2. **With Google Tink**, its AES-256-GCM-HKDF streaming encryption. A long file is encrypted in segments, each authenticated, in an order that cannot be changed nor cut, and the header is authenticated with them. Chalker adds the header, not a way of encrypting. The format is documented by Google and in [our reference](../../reference/backup-file.md); a second reader of it, in the tests, uses standard functions only.
3. **A recovery key of 24 characters**, 115 random bits and a character that shows typing errors. It is random, so no slow derivation of the kind made for passwords.
4. **A wrong key and a damaged file are two answers**: the header holds a check derived from the key. This tells accidents apart; a server that lies can make one look like the other, never make a false file open.
5. **What is saved is a copy made by SQLite itself** (`vacuum into`), checked, then deleted. The writes of the athlete wait for the copy only.
6. **A backup is read into a database of its own**, checked and migrated there. The one in use is not touched; #1094 puts it in place.

### The key on the phone (for #1093)

Accepted, built with #1093 ([the backups that the app makes on its own](../../reference/backups-of-the-app.md)):

- The recovery key is kept in a file of the app that Android never backs up, encrypted with AES-256-GCM by a key of the **Android Keystore**, which cannot leave the phone. Not the plugin of the database, whose store relies on `security-crypto`, which Google has deprecated.
- **That key asks for no unlocking**: the backup is made at night, with the phone locked. What protects it is the isolation of the app, as for the database. The key is worth more than the database, though: it also opens the backups that were already made.
- **Showing the recovery key again** asks for the finger, the face or the code of the phone, as in the mockup of #1087. It is a gate of the screen, against someone who holds the unlocked phone, not against code that runs as the app.
- If the Keystore loses its key, which happens on some phones, the athlete types their recovery key again, or takes a new one: the next backup is made with it, and the former ones keep the former key.
- The worker makes its own copy, under another name than `chalker-snapshot`, since the page may be making a backup too, then calls `BackupFile.seal` directly. It opens the database with the library of the plugin, SQLCipher: two SQLite libraries on one file in one process would lose each other's locks.

## Alternatives considered

- **Web Crypto in the page.** Nothing to add, but it encrypts in one piece, all in memory; cutting a file in segments safely would be cryptography of our own. It does not run with the app closed.
- **`javax.crypto` of Android.** The same: the segments would be ours, and Android holds a whole AES-GCM message in memory before it gives any of it back.
- **age (`age-encryption`).** A good format with tools of its own, but in the page. Its header has no place for ours, and its way with a password is slow on purpose, for nothing with a random key.
- **libsodium.** `secretstream` would do; it is one more native library for each kind of processor, where Tink uses the encryption of the phone.
- **SQLCipher, which the plugin brings.** The file would be a database encrypted page by page: not compressed, and no header of ours.
- **A pass phrase chosen by the athlete.** Easier to remember, and easier to guess for whoever holds the file.

## Consequences

- Tink was already in the app, brought by the plugin of the database (1.8.0, from 2023). Chalker now asks for it itself, in its present version, and keeps it up to date.
- CI runs the tests of the format in Java. The whole path, with the database, runs on an Android system by hand.
- A forgotten key cannot be made again (0066).
- An app for iPhones would need its own reader; the format is documented for that.
