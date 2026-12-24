import type { ReactNode } from "react";
import { classes } from "./classes";

export interface ListProps {
  children: ReactNode;
  name?: string;
  /** Their order matters: the movements of a part. */
  ordered?: boolean;
  /** Dashed and transparent, as a flat Card: a choice to make, not data. */
  flat?: boolean;
}

/** One bordered surface that groups rows: its children are Row, or <li> elements. */
export function List({ children, name, ordered, flat }: ListProps) {
  const Tag = ordered ? "ol" : "ul";
  return (
    <Tag className={classes("list", flat && "card-flat")} aria-label={name}>
      {children}
    </Tag>
  );
}
