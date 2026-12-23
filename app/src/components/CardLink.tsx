import type { ReactNode } from "react";
import { classes } from "./classes";
import { type Gap, gapClass } from "./gap";

/** An item of a <ul>: a card that is one link as a whole. Its title holds a StretchedLink. */
export function CardLink({ children, gap }: { children: ReactNode; gap?: Gap }) {
  return <li className={classes("card card-link", gapClass(gap))}>{children}</li>;
}
