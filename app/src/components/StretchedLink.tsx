import type { ReactNode } from "react";

export interface StretchedLinkProps {
  href: string;
  /** For a screen reader, when the text is not enough: the figure of a tile in words. */
  name?: string;
  children: ReactNode;
}

/** The link in the title of a CardLink: it covers the whole card. */
export function StretchedLink({ href, name, children }: StretchedLinkProps) {
  return (
    <a className="stretched" href={href} aria-label={name}>
      {children}
    </a>
  );
}
