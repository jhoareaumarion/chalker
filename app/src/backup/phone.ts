import { type PluginListenerHandle, registerPlugin } from "@capacitor/core";
import type { BackupFiles } from "./backup";

// The Android side of the backups, Backup.java. Those that are made on their own go on without a page: what is here only
// shows them and turns them on or off. The recovery key comes to the page to be shown, and at no other time.

/** Why the last backup was not made: the names of Backups.java. */
export type BackupProblem =
  /** No network. */
  | "offline"
  /** Nobody is signed in, or the sign-in has ended. */
  | "signed-out"
  /** The account is not in the group, or has no logbook on the site. */
  | "refused"
  /** They go to the account that turned them on, `owner`, and another one is signed in. */
  | "other-account"
  /** The newest one of the homelab is of another phone, which took over. */
  | "other-phone"
  /** The homelab does not answer as it should. */
  | "unavailable"
  /** It began to leave, and the homelab does not have all of it. */
  | "cut"
  /** The share of the athlete on the homelab. */
  | "full"
  | "too-large"
  /** The storage of the phone. */
  | "no-room"
  /** The Android Keystore lost what protects the recovery key. */
  | "no-key"
  | "failed";

/** A backup that the homelab has, and nothing else: `receivedAt` is by its clock. */
export interface StoredBackup {
  readonly id: string;
  readonly receivedAt: string;
  readonly size: number;
}

/** One that can be restored, with what its file is checked against. */
export interface RestorableBackup extends StoredBackup {
  readonly sha256: string;
}

export interface Progress {
  readonly done: number;
  /** 0 until the file is made. */
  readonly total: number;
}

export interface BackupState {
  readonly on: boolean;
  /** The account that turned them on: they go to no other. */
  readonly owner?: string;
  /**
   * The last one that the homelab confirmed. `mark` (src/storage/mark.ts) is what the logbook held in it, when this phone
   * made it and has restored none since.
   */
  readonly last?: StoredBackup & { readonly mark?: string };
  /** Why the one that was tried after it was not made. */
  readonly failed?: BackupProblem;
  readonly running?: Progress;
  /** How many tries have ended since the app was started. */
  readonly ended: number;
  /** More than 7 days without one, with something that is in none. */
  readonly late: boolean;
}

export interface BackupPhone {
  /** Once, when the page opens. `mark`: src/storage/mark.ts. */
  follow(options: { mark: string }): Promise<BackupState>;
  state(): Promise<BackupState>;
  /** With the key that was shown. The first backup starts. `again`: after a turnOff, for the account they went to. */
  turnOn(options: { again: boolean }): Promise<BackupState>;
  /** `erase`: those that were made go first; refused with a BackupProblem, and nothing is turned off. */
  turnOff(options: { erase: boolean }): Promise<BackupState>;
  /** Once they are off: the recovery key goes, and all that they keep on the phone. Fails when the key stays. */
  forget(): Promise<void>;
  /** Starts one, and does not wait for its end. */
  now(): Promise<void>;
  /** What the homelab has, the last received first. Refused with a BackupProblem. */
  list(): Promise<{ backups: StoredBackup[] }>;

  /** This phone sends again, in place of the one that took over. Starts one. */
  takeOver(): Promise<BackupState>;

  /** Those of the account that is signed in, the last received first, whatever the backups of this phone are. */
  restorable(): Promise<{ backups: RestorableBackup[] }>;
  /** Downloads one, in place of the one before: whole and checked, or refused with a code. Deleted by `remove`. */
  receive(options: { id: string; size: number; sha256: string }): Promise<{ path: string }>;
  stopReceiving(): Promise<void>;
  /**
   * The logbook is about to be replaced: no backup is made until `restored` or `notRestored`. `id`, `receivedAt` and
   * `size` are of the newest one of the homelab.
   */
  restoring(options: StoredBackup & { account: string }): Promise<void>;
  /** The logbook is as it was. */
  notRestored(): Promise<void>;
  /**
   * The logbook is now that of a backup: they are on, for this account. With the key of the phone when it has made
   * backups, `ownKey` when `key` is another one; else with `key`. Nothing leaves before a change.
   */
  restored(options: StoredBackup & { account: string; key?: string }): Promise<BackupState & { ownKey: boolean }>;
  /** The text of a file that the athlete chooses; none when they leave the window. */
  openKeyFile(): Promise<{ text?: string }>;

  /**
   * The key of this phone; `candidate` when it has none. One that has already made a backup is only given once the phone
   * is unlocked, with `title` in the window of Android: refused with "locked" otherwise.
   */
  setUpKey(options: { candidate: string; title: string }): Promise<{ key: string }>;
  showKey(options: { title: string }): Promise<{ key: string }>;
  /** The key that was typed, in place of the one the phone lost. */
  keepKey(options: { key: string }): Promise<BackupState>;
  /** A key is going to be typed. As when one is shown, Android takes no picture of the page and the keyboard learns nothing. */
  typeKey(): Promise<void>;
  /** The end of either. */
  hideKey(): Promise<void>;
  /** The key that is shown, to the clipboard, marked as a secret. */
  copyKey(): Promise<void>;
  /** The key that is shown, in a file, where the athlete says; not saved when they leave the window. */
  saveKey(options: { name: string }): Promise<{ saved: boolean }>;

  /** The answer to "copy". */
  copied(options: { done: boolean }): Promise<void>;
  addListener(name: "changed", listener: () => void): Promise<PluginListenerHandle>;
  /** Of `receive`. */
  addListener(name: "received", listener: (progress: Progress) => void): Promise<PluginListenerHandle>;
  addListener(name: "progress", listener: (progress: Progress) => void): Promise<PluginListenerHandle>;
  /** The worker wants a copy of the database there, where there is none: on screen, only the page may write it. */
  addListener(name: "copy", listener: (options: { path: string }) => void): Promise<PluginListenerHandle>;
}

/** In a browser, `npm run dev` alone, there is nothing of a backup to delete. */
export const phone = registerPlugin<BackupPhone & BackupFiles>("Backup", {
  web: { remove: async () => {}, forget: async () => {} },
});
