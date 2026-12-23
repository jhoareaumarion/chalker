import type { ReactNode } from "react";

/** Short lines that are read, not tapped. Its children are <li> elements. */
export function BulletList({ children }: { children: ReactNode }) {
  return <ul className="bullets">{children}</ul>;
}
