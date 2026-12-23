import type { ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

export interface TextLinkProps {
  href: string;
  children: ReactNode;
  /** Before the text. */
  icon?: IconName;
  /** After the text: « Tous les lifts › ». */
  iconAfter?: IconName;
  /** Replaces the text for a screen reader. */
  name?: string;
}

/** A quiet link with an icon, as tall as a button. */
export function TextLink({ href, children, icon, iconAfter, name }: TextLinkProps) {
  return (
    <a className="text-link" href={href} aria-label={name}>
      {icon && <Icon name={icon} small />}
      {children}
      {iconAfter && <Icon name={iconAfter} small />}
    </a>
  );
}
