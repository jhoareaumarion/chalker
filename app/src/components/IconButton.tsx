import type { Ref } from "react";
import { type ButtonLook, buttonClass } from "./buttonLook";
import { Icon, type IconName } from "./Icon";

export interface IconButtonProps {
  icon: IconName;
  /** What it does, for a screen reader: « Monter la partie 2 ». */
  name: string;
  /** The short text shown under a mouse: « Monter ». */
  title?: string;
  look?: ButtonLook;
  disabled?: boolean;
  /** Has nothing to do for now, but keeps the focus: the arrows at the end of a row. */
  inactive?: boolean;
  onClick?: (() => void) | undefined;
  ref?: Ref<HTMLButtonElement>;
}

/** A square button with an icon alone. */
export function IconButton({ icon, name, title, look, disabled, inactive, onClick, ref }: IconButtonProps) {
  return (
    <button
      ref={ref}
      type="button"
      className={buttonClass({ look }, "btn-icon")}
      aria-label={name}
      title={title}
      disabled={disabled}
      aria-disabled={inactive || undefined}
      onClick={inactive ? undefined : onClick}
    >
      <Icon name={icon} />
    </button>
  );
}
