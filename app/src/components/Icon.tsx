import { iconSprite } from "../design";
import { classes } from "./classes";

/** The icons of the design system, assets/icons.svg. */
export const iconNames = [
  "i-back",
  "i-camera",
  "i-check",
  "i-chevron",
  "i-copy",
  "i-die",
  "i-down",
  "i-dumbbell",
  "i-edit",
  "i-flame",
  "i-home",
  "i-image",
  "i-info",
  "i-list",
  "i-lock",
  "i-logout",
  "i-minus",
  "i-more",
  "i-notepad",
  "i-offline",
  "i-pause",
  "i-play",
  "i-plus",
  "i-profile",
  "i-prs",
  "i-search",
  "i-sessions",
  "i-skills",
  "i-sort",
  "i-sprout",
  "i-star",
  "i-target",
  "i-trash",
  "i-trophy",
  "i-up",
  "i-warn",
  "i-x",
] as const;

export type IconName = (typeof iconNames)[number];

/** An icon, always beside a text that says the same, or in a control that has a name. */
export function Icon({ name, small, className }: { name: IconName; small?: boolean; className?: string }) {
  return (
    <svg className={classes("icon", small && "icon-sm", className)} aria-hidden="true" focusable="false">
      <use href={`${iconSprite}#${name}`} />
    </svg>
  );
}
