import { Capacitor } from "@capacitor/core";
import { homelab } from "./homelab";
import { type AboutPhone, phone } from "./phone";

export type { AboutPhone } from "./phone";

// The athlete's account on the homelab, needed to import and to back up, and for nothing else (ADR 0066). The tokens are
// kept and used by the phone alone: Account.java, docs/explanation/adr/0068-sign-in-from-the-app.md.

export { type Account, HomelabError, type SignInEnd } from "./homelab";

const homelabOfThePhone = homelab(phone);

export const {
  /** Who is signed in: `useStore(account)`. */
  account,
  /** Opens the sign-in page over the app. Signed in already, it ends at once; `another` always asks for the password. */
  signIn,
  /**
   * Reads an address of Chalker, « /api/v1/... », as the athlete who is signed in. The body is read from the network as
   * it is asked for, and the connection closes at its end, when `signal` is aborted, when the body is cancelled, and by
   * itself when nothing is read for a minute. Fails with a HomelabError, before the body or in it, or with the reason of
   * the signal. Any other answer than those of HomelabError is given, 404 and 429 included: read `ok`.
   */
  apiFetch,
  /** Sends a value to Chalker: `post("report", report)`. Another address is one line of `PostTo` and one of Posts.java. */
  post,
} = homelabOfThePhone;

/**
 * Forgets the account on this phone, with or without a network. The logbook stays. Fails when the phone could not forget
 * it: somebody is still signed in. In a browser, `npm run dev` alone, nobody ever is.
 */
export const signOut = async () => {
  if (Capacitor.isNativePlatform()) await homelabOfThePhone.signOut();
};

/** Opens the site in the browser: its home page, or the entries that wait to be sent. */
export const openSite = (page?: "outbox") => phone.openSite(page ? { page } : {});

/** The versions and the model of the phone; a dash for each in a browser, `npm run dev` alone. */
export const aboutPhone = (): Promise<AboutPhone> =>
  Capacitor.isNativePlatform() ? phone.about() : Promise.resolve({ app: "-", android: "-", model: "-" });

/** Once, when the app opens. */
export function followAccount() {
  if (Capacitor.isNativePlatform()) void homelabOfThePhone.open();
}
