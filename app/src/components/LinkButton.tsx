import type { MouseEvent, ReactNode } from "react";
import { type ButtonStyle, buttonClass } from "./buttonLook";
import { Icon, type IconName } from "./Icon";

export interface LinkButtonProps extends ButtonStyle {
  children: ReactNode;
  /** Without an address, the link is shown as unavailable. */
  href?: string | undefined;
  /** Before the link is followed, which it can prevent. */
  onClick?: (event: MouseEvent) => void;
  icon?: IconName;
  /** Replaces the text for a screen reader. */
  name?: string;
  /** Covers the whole card it is in, when the card has no other link. */
  stretched?: boolean;
}

/** A link to another page that looks like a button. */
export function LinkButton({ children, href, onClick, icon, name, stretched, ...style }: LinkButtonProps) {
  const content = (
    <>
      {icon && <Icon name={icon} />}
      {children}
    </>
  );
  return href === undefined ? (
    // biome-ignore lint/a11y/useValidAnchor: an unavailable link cannot be reached, as on the site.
    <a className={buttonClass(style)} role="link" aria-disabled="true" aria-label={name}>
      {content}
    </a>
  ) : (
    <a className={buttonClass(style, stretched && "stretched")} href={href} onClick={onClick} aria-label={name}>
      {content}
    </a>
  );
}
