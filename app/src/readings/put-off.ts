import type { Brand } from "../connections/connections";
import { store } from "../store";

// « Plus tard », on Accueil: nothing more is said there of a brand until the next day, as for the backups.

const key = (brand: Brand) => `brand-notice-put-off-${brand}`;

/** Moves when a notice is put off. */
export const putOffs = store(0);

export const isPutOff = (brand: Brand, today: string) => localStorage.getItem(key(brand)) === today;

export function putOff(today: string, ...brands: readonly Brand[]) {
  for (const brand of brands) localStorage.setItem(key(brand), today);
  putOffs.set(putOffs.get() + 1);
}

export function forgetPutOff() {
  localStorage.removeItem(key("polar"));
  localStorage.removeItem(key("withings"));
}
