import type { ReactNode } from "react";

/** The secondary actions at the end of a block, one under the other on a phone. A destructive one is last. */
export function ButtonRow({ children }: { children: ReactNode }) {
  return <div className="btn-row">{children}</div>;
}
