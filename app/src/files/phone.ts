import { registerPlugin } from "@capacitor/core";

// The Android side of the files of the athlete's own, LogbookFiles.java. Where a file goes, and which one is read, is
// only what Android's own window says: the page is given no address of a file.

export interface LogbookFile {
  /** `kept`: this phone has a key that was checked or typed. `lost`: the backups are on, and Android lost theirs. */
  key(): Promise<{ kept: boolean; lost: boolean }>;

  /** Android's window makes the file, empty; `chosen` is false when the athlete leaves it. */
  chooseDestination(options: { name: string; type: string }): Promise<{ chosen: boolean }>;
  /** A part of a text, after the ones before. The `last` one gives the name of the file, once it is read back whole. */
  write(options: { text: string; last: boolean }): Promise<{ name?: string }>;
  /** The backup that `make` has just made, in the file that was chosen. The same answer. */
  writeBackup(): Promise<{ name?: string }>;
  /** Deletes the file that was chosen, and what was made for it. `write` and `writeBackup` do it when they fail. */
  discard(): Promise<void>;

  /** Android's window gives the file to restore. Refused with "not-a-backup" for another file. */
  chooseSource(): Promise<{ chosen: boolean }>;
  /** Copies it where a backup is opened from; `remove` of the backups deletes it. */
  receive(): Promise<{ path: string }>;
  stopReceiving(): Promise<void>;
}

export const logbookFile = registerPlugin<LogbookFile>("LogbookFile");
