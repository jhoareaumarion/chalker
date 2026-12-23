import type { ReactNode } from "react";
import { PartHeading } from "./PartHeading";
import { TileRow } from "./TileRow";

export interface PartTilesProps {
  /** « AMRAP 12′ ». */
  title: string;
  /** What was written in words, one line each. */
  lines?: readonly string[];
  /** MovementTile elements. */
  children?: ReactNode;
}

/** A part of a session on its card: its title, then a tile for each movement. */
export function PartTiles({ title, lines = [], children }: PartTilesProps) {
  return (
    <section className="part-tiles" aria-label={title}>
      <PartHeading level="p">{title}</PartHeading>
      {lines.length > 0 && (
        <ul className="part-written">
          {lines.map((line, at) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
            <li key={at}>{line}</li>
          ))}
        </ul>
      )}
      {children && <TileRow>{children}</TileRow>}
    </section>
  );
}
