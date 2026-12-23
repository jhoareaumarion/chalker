import { type PluginListenerHandle, registerPlugin } from "@capacitor/core";

// Google Play's in-app updates, by the small module of the Android project: PlayUpdate.java. The numbers are Google's:
// https://developer.android.com/reference/com/google/android/play/core/install/model/package-summary

export interface Progress {
  status: number;
  /** In bytes. */
  done: number;
  total: number;
  error: number;
}

export interface Version extends Progress {
  availability: number;
  /** From 0 to 5, given by CI when it publishes the version: 5 when it is important, else 0. */
  priority: number;
  /** Google Play accepts to download it while the app is used. */
  flexible: boolean;
}

/** Google's InstallStatus. */
export const Status = {
  pending: 1,
  downloading: 2,
  installing: 3,
  installed: 4,
  failed: 5,
  canceled: 6,
  downloaded: 11,
} as const;

export const UPDATE_AVAILABLE = 2;
/** The phone cannot take it now: its storage is full, or its battery is low. */
export const INSTALL_NOT_ALLOWED = -6;
/** What the athlete answers in the window of Google Play. */
export const ACCEPTED = -1;
export const REFUSED = 0;

export interface GooglePlay {
  /** Refused without Google Play, without a network, or when the app was installed from an APK. */
  check(): Promise<Version>;
  /** Opens the window of Google Play, and gives what the athlete answers. */
  start(): Promise<{ answer: number }>;
  /** Restarts the app to install what was downloaded. */
  restart(): Promise<void>;
  addListener(name: "progress", listener: (progress: Progress) => void): Promise<PluginListenerHandle>;
}

export const googlePlay = registerPlugin<GooglePlay>("PlayUpdate");
