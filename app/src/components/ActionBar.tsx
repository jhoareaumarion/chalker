import type { ReactNode } from "react";

/**
 * The bar at the bottom of a page, with the action the page exists for. A way out comes before it. It must be inside
 * the .page element; it stays above the tab bar where there is one.
 */
export function ActionBar({ children }: { children: ReactNode }) {
  return <div className="actionbar">{children}</div>;
}
