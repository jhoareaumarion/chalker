import type { ReactNode } from "react";

export interface TitleRowProps {
  /** The heading, an <h1> or an <h2>. */
  children: ReactNode;
  /** The buttons at the end of the line. */
  actions?: ReactNode;
}

/** A title with its buttons on the right; they go under it when the line is too narrow. */
export function TitleRow({ children, actions }: TitleRowProps) {
  return (
    <div className="title-row">
      {children}
      {actions && <div className="title-actions">{actions}</div>}
    </div>
  );
}
