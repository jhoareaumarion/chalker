import { store } from "../../store";

/** The part just marked, which the page of its session says once: the TempData of the site. */
export const marked = store<{ readonly sessionId: string; readonly name: string } | null>(null);
