import { type PluginListenerHandle, registerPlugin } from "@capacitor/core";

// Signing in and calling Chalker, by Account.java. The tokens stay there: no call gives one to the page.

export interface SignedIn {
  /** The address of the account, as the sign-in page knows it; none when nobody is signed in. */
  name?: string;
}

/** Why something could not be done: the codes of Account.java. */
export type Problem = "offline" | "signed-out" | "not-member" | "unknown-athlete" | "unavailable";

/** The addresses of Chalker that can be posted to, by name: Java holds them (Posts.java). */
export type PostTo = "report" | "movement" | "switch" | "athlete";

/** What Chalker answered to a post, with any status. */
export interface Posted {
  status: number;
  body: string;
}

/** The versions of the app and of Android, and the model of the phone. */
export interface AboutPhone {
  app: string;
  android: string;
  model: string;
}

export interface Head {
  /** Names the answer for `read` and `close`. */
  id: number;
  status: number;
  /** Its content type. */
  type: string;
}

export interface Phone {
  /** Who is signed in. The page asks when it opens: what a page before it was receiving is closed. */
  open(): Promise<SignedIn>;
  /** Opens the sign-in page over the app, and ends when the athlete comes back. */
  signIn(options: { another: boolean }): Promise<{ result: "signed-in" | "left" | "refused"; name?: string }>;
  signOut(): Promise<void>;
  /** Its home page, or « À envoyer ». */
  openSite(options: { page?: "outbox" }): Promise<void>;
  /** A JSON text, as the athlete who is signed in. */
  post(options: { to: PostTo; body: string }): Promise<Posted>;
  about(): Promise<AboutPhone>;
  /** Ends with the first byte of the answer. `id` is chosen by the page, which can so close a request that waits. */
  request(options: { id: number; path: string }): Promise<Head>;
  /** The next piece, in base64, when it is asked for; no piece at the end. */
  read(options: { id: number }): Promise<{ piece?: string }>;
  close(options: { id: number }): Promise<void>;
  addListener(name: "changed", listener: (signedIn: SignedIn) => void): Promise<PluginListenerHandle>;
}

export const phone = registerPlugin<Phone>("Account");
