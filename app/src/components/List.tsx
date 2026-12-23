import type { ReactNode } from "react";

/** One bordered surface that groups rows: its children are Row, or <li> elements. */
export function List({ children, name }: { children: ReactNode; name?: string }) {
  return (
    <ul className="list" aria-label={name}>
      {children}
    </ul>
  );
}
