import { type ReactNode, useId } from "react";
import { classes } from "./classes";
import { type MuscleIntensities, MuscleMap, type MusclePalette } from "./MuscleMap";

export interface MuscleCardProps {
  /** « Muscles sollicités ». */
  title: string;
  muscles: MuscleIntensities;
  palette?: Extract<MusclePalette, "volume">;
  /** The same muscles, written: « Principaux », « Quadriceps, fessiers ». 0 is for those that did not work. */
  levels: readonly { intensity: 0 | 1 | 2 | 3; name: string; muscles: string }[];
  /** Without its frame: alone in a tab of the page of a session. */
  bare?: boolean;
  /** Where it comes from. */
  children?: ReactNode;
}

/** The muscles a lift, a session or a few weeks work: the map, then their names by level. */
export function MuscleCard({ title, muscles, palette, levels, bare, children }: MuscleCardProps) {
  const id = useId();
  const heat = (intensity: number) =>
    intensity === 0 ? "heat-off" : palette ? `heat-${palette}-${intensity}` : `heat-${intensity}`;
  return (
    <section className={classes(bare ? "session-fold-muscles" : "card", "lift-anatomy")} aria-labelledby={id}>
      <div className="lift-anatomy-map">
        <MuscleMap muscles={muscles} palette={palette} />
      </div>
      <div className="lift-anatomy-body stack-sm">
        <h2 id={id}>{title}</h2>
        <dl className="muscle-levels">
          {levels.map(({ intensity, name, muscles: names }) => (
            <div key={intensity}>
              <dt>
                <span className={`heat ${heat(intensity)}`} aria-hidden="true" />
                {name}
              </dt>
              <dd>{names}</dd>
            </div>
          ))}
        </dl>
        {children && <p className="muted small">{children}</p>}
      </div>
    </section>
  );
}
