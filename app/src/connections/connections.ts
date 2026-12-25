import { Capacitor } from "@capacitor/core";
import { brands } from "./brands";
import { connectionsPhone } from "./phone";

// The connections of the athlete to Polar and Withings (ADR 0069, docs/reference/connections-of-the-app.md). The accesses
// are kept and used by the phone alone: BrandAccess.java.

export { type BrandAnswer, type ConnectEnd, ConnectionError } from "./brands";
export type { Brand, ConnectionState, Connections, Withdrawal } from "./phone";

const brandsOfThePhone = brands(connectionsPhone);

export const {
  /** The state of each brand, null until the phone has said: `useStore(connections)`. */
  connections,
  /**
   * How a `connect` ended whose page Android had stopped meanwhile; null when there is none. Who shows it sets it back to
   * null.
   */
  interrupted,
  /** Opens the page of a brand over the app. Never fails. */
  connect,
  /**
   * Reads the data of the athlete at a brand: the status and the body, whatever they are. Withings answers 200 to
   * everything, with a status of its own in the body. The access is added, and renewed, by the phone.
   *
   * Polar: `/v3/exercises`, `/v3/exercises/<id>` (fields `samples` and `zones`), `/v3/users/sleep` and
   * `/v3/users/nightly-recharge`, both with `/<yyyy-mm-dd>` too; 403: the athlete has conditions to accept at Polar.
   * Withings: `/measure` (fields `meastypes`, `category`, `startdate`, `enddate`, `lastupdate`, `offset`).
   * Nothing else: BrandAccess.java says what may be asked. Fails with a ConnectionError.
   */
  askBrand,
  /**
   * Forgets the access on this phone, with or without a network, then withdraws it at the brand when that can be. Fails
   * when the phone could not forget it: the brand is still connected.
   */
  disconnect,
} = brandsOfThePhone;

/** Forgets every access, for the erasing of everything. Fails when the phone could not. */
export const forgetConnections = async () => {
  if (Capacitor.isNativePlatform()) await brandsOfThePhone.forget();
};

/** Once, when the app opens. */
export function followConnections() {
  if (Capacitor.isNativePlatform()) void brandsOfThePhone.follow();
}
