import type { ReactNode } from "react";
import { classes } from "./classes";

/** The secondary actions at the end of a block, one under the other on a phone. A destructive one is last. */
export function ButtonRow({ children, className }: { children: ReactNode; className?: string }) {
  return <div className={classes("btn-row", className)}>{children}</div>;
}
