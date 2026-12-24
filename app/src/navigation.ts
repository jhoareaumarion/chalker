import { useEffect, useEffectEvent } from "react";
import { store } from "./store";
import { isTab } from "./tabs";

// Where the athlete is, and what back does. The history of the browser is not used: it cannot leave out the tabs
// visited before, and Android has to know beforehand whether back leaves the app.

/** One page that is open. It stays drawn, hidden, under the pages opened from it: back finds it as it was left. */
export interface Place {
  key: number;
  address: string;
  /** How far it was scrolled when it was left. */
  scroll: number;
}

/** Accueil, then another tab, then the pages opened one from the other. The last one is on screen. */
export type Places = readonly [Place, ...Place[]];

let keys = 0;
const place = (address: string): Place => ({ key: keys++, address, scroll: 0 });

export const start = (): Places => [place("/")];

/** After a link: a tab takes the place of the other tab and its pages, a page comes over the one on screen. */
export function opened(places: Places, address: string): Places {
  const [home, second] = places;
  if (places.at(-1)?.address === address) return places;
  if (address === home.address) return [home];
  if (!isTab(address)) return [...places, place(address)];
  return [home, second?.address === address ? second : place(address)];
}

/** After back, when nothing on the page took it. */
export function left(places: Places): Places {
  const [home, ...others] = places;
  return [home, ...others.slice(0, -1)];
}

/** After a change: the pages on top that it has made old are closed, then this one is opened. */
export function replaced(places: Places, old: (address: string) => boolean, address: string): Places {
  const [home, ...others] = places;
  while (others.length > 0 && old(others.at(-1)?.address ?? "")) others.pop();
  return opened([home, ...others], address);
}

/** The tab that is marked: the one the page was opened from. */
export function tabOf([home, second]: Places): string {
  return second && isTab(second.address) ? second.address : home.address;
}

const current = store(start());
export const places = { get: current.get, subscribe: current.subscribe };

function go(next: Places) {
  const now = current.get();
  // The tab that is already on screen.
  if (next === now) return scrollTo(0, 0);
  const leaving = now.at(-1);
  if (leaving) leaving.scroll = scrollY;
  current.set(next);
}

/** Opens a page, as a link to `#/profile/time-zone` does; « /profile/time-zone ». */
export function open(address: string) {
  go(opened(current.get(), address));
}

/**
 * Leaves every page that is open, for these: the first one is what back leaves the app from, « / » unless the logbook
 * has not begun. All of them are drawn anew.
 */
export function restart(first: string, ...others: readonly string[]) {
  current.set([place(first), ...others.map(place)]);
}

/** Closes the pages under the one on screen, which stays as it is. */
export function closeOthers() {
  const [home, ...others] = current.get();
  const onScreen = others.at(-1);
  if (onScreen) current.set([place(home.address), onScreen]);
}

/** « replaced » on what is open: once a form is saved, back does not return to it. */
export const openInPlace = (old: (address: string) => boolean, address: string) =>
  go(replaced(current.get(), old, address));

/** The address of a link that does what the back button of Android does: `<BackTitle href={BACK} … />`. */
export const BACK = "#back";

const takers = store<readonly (() => void)[]>([]);

/**
 * While `active`, back calls `onBack` and does nothing else: a dialog closes, a form shows the step before, a run asks
 * its question. The last one that became active goes first.
 */
export function useBack(active: boolean, onBack: () => void) {
  const take = useEffectEvent(onBack);
  useEffect(() => {
    if (!active) return;
    const taker = () => take();
    takers.set([...takers.get(), taker]);
    return () => takers.set(takers.get().filter((other) => other !== taker));
  }, [active]);
}

/** The back button or the back gesture of Android, or a link to BACK. */
export function back() {
  const taker = takers.get().at(-1);
  if (taker) taker();
  else close();
}

/** Closes the page on screen, also from its dialog, which would take `back`. */
export function close() {
  if (current.get().length > 1) go(left(current.get()));
}

/** False on Accueil alone: back is then for Android, which leaves the app with its own animation. */
export const backStaysInside = {
  get: () => takers.get().length > 0 || current.get().length > 1,
  subscribe(listener: () => void) {
    const ends = [takers.subscribe(listener), current.subscribe(listener)];
    return () => {
      for (const end of ends) end();
    };
  },
};

/** Links to `#/…` and to BACK open a page of the app; the address of the browser never changes. */
export function followLinks() {
  document.addEventListener("click", (event) => {
    if (event.defaultPrevented || !(event.target instanceof Element)) return;
    const href = event.target.closest("a[href]")?.getAttribute("href");
    if (href !== BACK && !href?.startsWith("#/")) return;
    event.preventDefault();
    if (href === BACK) back();
    else open(href.slice(1));
  });
}

let late: MutationObserver | undefined;

/** To the title of the page: a screen reader says where the athlete is. */
export function focusTitle() {
  late?.disconnect();
  // The first one: for a moment, React leaves the same id to the page that it hides, which comes after.
  const page = document.querySelector("#contenu");
  if (!page || focused(page)) return;
  // The title is read with the data, and is there a moment later, unless the athlete has gone on.
  late = new MutationObserver((_, observer) => {
    if (page.contains(document.activeElement) || focused(page)) observer.disconnect();
  });
  late.observe(page, { childList: true, subtree: true });
}

function focused(page: Element): boolean {
  const title = page.querySelector<HTMLElement>("h1");
  if (!title) return false;
  title.tabIndex = -1;
  title.focus({ preventScroll: true });
  return true;
}
