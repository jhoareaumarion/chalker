import { type PluginListenerHandle, registerPlugin } from "@capacitor/core";

// The connections to Polar and Withings, by Connections.java (ADR 0069). The tokens stay there: no call gives one to the
// page.

export type Brand = "polar" | "withings";

/**
 * - "paused": the access of Withings waits for a sign-in to Chalker, and is still good;
 * - "lost": the brand takes the access no more, only the athlete can connect again.
 */
export type ConnectionState = "none" | "connected" | "paused" | "lost";

export type Connections = Readonly<Record<Brand, ConnectionState>>;

/** Why something could not be done: the codes of BrandAccess.java. */
export type ConnectionProblem =
  | "offline"
  | "unavailable"
  // Connecting: as those of the account.
  | "signed-out"
  | "not-member"
  | "unknown-athlete"
  // Reading.
  | "paused"
  | "lost"
  | "not-connected";

/** How the page of a brand ended. */
export type ConnectResult = "connected" | "left" | "denied";

/** "by-hand": the athlete withdraws the access at the brand; "offline" and "failed" too, since the phone has forgotten it. */
export type Withdrawal = "done" | "offline" | "failed" | "by-hand";

export interface ConnectionsPhone {
  open(): Promise<Connections>;
  /** Opens the page of the brand over the app, and ends when the athlete comes back. */
  connect(options: { brand: Brand }): Promise<{ result: ConnectResult }>;
  ask(options: {
    brand: Brand;
    path: string;
    fields: Readonly<Record<string, string>>;
  }): Promise<{ status: number; body: string }>;
  disconnect(options: { brand: Brand }): Promise<{ withdrawal: Withdrawal }>;
  /** Forgets every access. */
  forget(): Promise<void>;
  addListener(name: "changed", listener: (all: Connections) => void): Promise<PluginListenerHandle>;
  /** The end of a `connect` whose page is gone: Android stopped the app behind the page of the brand. */
  addListener(
    name: "ended",
    listener: (end: { brand: Brand; result?: ConnectResult; problem?: string }) => void,
  ): Promise<PluginListenerHandle>;
}

export const connectionsPhone = registerPlugin<ConnectionsPhone>("Connections");
