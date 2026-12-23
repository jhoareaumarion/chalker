import { classes } from "./classes";

/** The day the cards under it are on: an item of the same <ul>. */
export function DayHeading({ children, today }: { children: string; today?: boolean }) {
  return <li className={classes("day-sep eyebrow", today && "is-today")}>{children}</li>;
}
