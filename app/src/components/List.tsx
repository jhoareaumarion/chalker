import type { ReactNode } from "react";

export interface ListProps {
  children: ReactNode;
  name?: string;
  /** Their order matters: the movements of a part. */
  ordered?: boolean;
}

/** One bordered surface that groups rows: its children are Row, or <li> elements. */
export function List({ children, name, ordered }: ListProps) {
  const Tag = ordered ? "ol" : "ul";
  return (
    <Tag className="list" aria-label={name}>
      {children}
    </Tag>
  );
}
