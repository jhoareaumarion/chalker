import type { ReactNode, Ref } from "react";
import { type ButtonStyle, buttonClass } from "./buttonLook";
import { Icon, type IconName } from "./Icon";

export interface ButtonProps extends ButtonStyle {
  children: ReactNode;
  icon?: IconName;
  /** Replaces the text for a screen reader, when the text alone is not enough: « Supprimer la séance du 3 déc. ». */
  name?: string | undefined;
  type?: "button" | "submit";
  disabled?: boolean | undefined;
  /** What the button started is not finished: a half ring turns after the label, and it cannot be pressed again. */
  busy?: boolean;
  onClick?: (() => void) | undefined;
  ref?: Ref<HTMLButtonElement>;
}

/** A button with a text. An action; for another page, use LinkButton. */
export function Button({ children, icon, name, type = "button", disabled, busy, onClick, ref, ...style }: ButtonProps) {
  return (
    <button
      ref={ref}
      type={type}
      className={buttonClass(style, busy && "is-busy")}
      aria-label={name}
      aria-busy={busy || undefined}
      disabled={disabled || busy}
      onClick={onClick}
    >
      {icon && <Icon name={icon} />}
      {children}
    </button>
  );
}
