import { store } from "../store";
import {
  ACCEPTED,
  type GooglePlay,
  INSTALL_NOT_ALLOWED,
  type Progress,
  REFUSED,
  Status,
  UPDATE_AVAILABLE,
  type Version,
} from "./googlePlay";

/** What Accueil shows about a new version. */
export type Offer =
  | { state: "none" }
  | { state: "offered" }
  /** `total` is 0 until Google Play says it. */
  | { state: "downloading"; done: number; total: number }
  | { state: "ready" }
  /** `network`: likely the cause. Google Play has no code for it, only one for a phone that is full or low. */
  | { state: "failed"; network: boolean };

const none: Offer = { state: "none" };
const failed = (error: number): Offer => ({ state: "failed", network: error !== INSTALL_NOT_ALLOWED });
const downloading = ({ done, total }: Pick<Progress, "done" | "total">): Offer => ({
  state: "downloading",
  done,
  total,
});

/** Where the day of the last « Plus tard » is kept. */
export interface Kept {
  read: () => string | null;
  write: (day: string) => void;
}

/**
 * The offer of an important version (#1072), from what Google Play says. Google Play is asked by `refresh`, when the
 * app opens or comes back to the front and when a session ends; `progress` receives what it says by itself.
 */
export function updateOffer(
  play: Pick<GooglePlay, "check" | "start" | "restart">,
  kept: Kept,
  today = () => new Date().toDateString(),
) {
  const offer = store<Offer>(none);
  let asking = false;

  function seen({ status, done, total, availability, flexible, priority }: Version): Offer {
    if (status === Status.pending || status === Status.downloading) return downloading({ done, total });
    if (status === Status.downloaded) return { state: "ready" };
    if (availability !== UPDATE_AVAILABLE || !flexible || priority === 0 || kept.read() === today()) return none;
    // A failure stays until the athlete answers it.
    const now = offer.get();
    return now.state === "failed" ? now : { state: "offered" };
  }

  /** « Plus tard ». A download that is ready is offered again at the next opening, the rest the next day. */
  function later() {
    if (offer.get().state !== "ready") kept.write(today());
    offer.set(none);
  }

  async function refresh() {
    asking = false;
    try {
      offer.set(seen(await play.check()));
    } catch {
      // Without Google Play or a network there is nothing to offer.
    }
  }

  return {
    get: offer.get,
    subscribe: offer.subscribe,
    refresh,
    later,

    progress({ status, done, total, error }: Progress) {
      if (status === Status.pending || status === Status.downloading) offer.set(downloading({ done, total }));
      else if (status === Status.downloaded) offer.set({ state: "ready" });
      else if (status === Status.failed) offer.set(failed(error));
      // Stopped from Google Play.
      else if (status === Status.canceled) later();
      else if (status === Status.installing || status === Status.installed) offer.set(none);
    },

    /** « Mettre à jour » and « Réessayer »: the window of Google Play, then the download. */
    async start() {
      if (asking) return;
      asking = true;
      const before = offer.get();
      try {
        const { answer } = await play.start();
        if (answer === REFUSED) later();
        else if (answer !== ACCEPTED) offer.set(failed(0));
        // Unless the download has already said more.
        else if (offer.get() === before) offer.set(downloading({ done: 0, total: 0 }));
      } catch (error) {
        offer.set(failed(Number((error as { code?: string }).code ?? 0)));
      }
      asking = false;
    },

    /** « Redémarrer »: Android closes the app, installs and opens it again. */
    async restart() {
      try {
        await play.restart();
      } catch {
        await refresh();
      }
    },
  };
}
