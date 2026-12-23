import { classes } from "./classes";

/**
 * How loud a button is. None: outlined, the default. "primary": the one action the page exists for. "ghost": the way
 * out. "danger": enters a destruction. "danger-solid": confirms it. "timer", "timer-solid" and "skip": the run only.
 */
export type ButtonLook = "primary" | "ghost" | "danger" | "danger-solid" | "timer" | "timer-solid" | "skip";

export interface ButtonStyle {
  look?: ButtonLook | undefined;
  /** Smaller text and padding, same height to tap. */
  small?: boolean | undefined;
  /** The width of its container. */
  block?: boolean | undefined;
}

export function buttonClass({ look, small, block }: ButtonStyle, ...more: (string | false | undefined)[]) {
  return classes("btn", look && `btn-${look}`, small && "btn-sm", block && "btn-block", ...more);
}
