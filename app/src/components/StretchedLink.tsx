import type { ReactNode } from "react";

/** The link in the title of a CardLink: it covers the whole card. */
export function StretchedLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a className="stretched" href={href}>
      {children}
    </a>
  );
}
