import type { ReactNode } from "react";
import { classes } from "./classes";
import { type Gap, gapClass } from "./gap";

export interface CardProps {
  children: ReactNode;
  gap?: Gap;
  /** Dashed and transparent: something that is not there yet. */
  flat?: boolean;
  /** The id of its title. The card is then a section with that name. */
  labelledBy?: string;
}

/** A bordered surface. */
export function Card({ children, gap, flat, labelledBy }: CardProps) {
  const className = classes("card", flat && "card-flat", gapClass(gap));
  return labelledBy ? (
    <section className={className} aria-labelledby={labelledBy}>
      {children}
    </section>
  ) : (
    <div className={className}>{children}</div>
  );
}
