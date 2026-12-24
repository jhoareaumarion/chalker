import { type PluginListenerHandle, registerPlugin } from "@capacitor/core";
import type { ReminderList } from "./list";

/** "denied": Android blocks the notifications of Chalker, which only its settings change. */
export type ReminderState = "on" | "off" | "denied";

/** Reminders.java. */
export const phone = registerPlugin<{
  set(list: ReminderList): Promise<void>;
  state(): Promise<{ state: ReminderState }>;
  /** Asks the permission to notify, when it is still to be asked. */
  turnOn(options: { channel: string }): Promise<{ state: ReminderState }>;
  turnOff(): Promise<{ state: ReminderState }>;
  /** Nothing kept, nothing shown, and off. */
  forget(): Promise<{ state: ReminderState }>;
  test(options: { title: string; body: string; address: string }): Promise<void>;
  /** A notification was tapped. */
  addListener(event: "opened", listener: (tap: { address: string }) => void): Promise<PluginListenerHandle>;
}>("Reminders");
