import { open, places } from "../../navigation";
import type { BookedClass } from "../../rules/bookings";
import { store, useStore } from "../../store";

// The class that « Préparer » was pressed on, for as long as « Quel type de séance ? » is open (ADR 0072, section 5): the
// pages after it are those of « Nouvelle séance ». The entry then keeps it, with its draft.

const CHOOSE = "/sessions/choose";

const held = store<BookedClass | null>(null);
/** The page that was opened for it. */
let page: number | null = null;

places.subscribe(() => {
  if (page === null || places.get().some(({ key }) => key === page)) return;
  page = null;
  held.set(null);
});

export function prepare({ name, day, startsAt, endsAt }: BookedClass) {
  page = null;
  held.set({ name, day, startsAt, endsAt });
  open(CHOOSE);
  page = places.get().at(-1)?.key ?? null;
}

export const preparing = held.get;
export const usePreparing = () => useStore(held);
