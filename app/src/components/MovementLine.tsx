import type { ReactNode } from "react";
import { EffortPill, type EffortPillProps } from "./EffortPill";
import { FigurePictogram } from "./FigurePictogram";
import { LiftMax, type LiftMaxProps } from "./LiftMax";
import { type SetLine, SetLines } from "./SetLines";

export interface MovementLineProps {
  /** Draws its figure: « Thruster ». */
  movement: string;
  /** The line: « 12 Thruster – 40 kg ». */
  children: ReactNode;
  /** When its lift has a 1RM: the effort of its one load, or its sets when it has several. */
  effort?: { max: LiftMaxProps } & ({ pill: EffortPillProps } | { sets: readonly SetLine[] });
}

/** A movement of a part, on the page of a session: an item of a <ul className="movement-lines">. */
export function MovementLine({ movement, children, effort }: MovementLineProps) {
  return (
    <li className="has-figure">
      <FigurePictogram movement={movement} />
      <div className="line-body">
        {!effort && children}
        {effort && "pill" in effort && (
          <>
            <div className="set-row">
              <span>{children}</span>
              <EffortPill {...effort.pill} />
            </div>
            <div className="lift-head">
              <LiftMax {...effort.max} />
            </div>
          </>
        )}
        {effort && "sets" in effort && (
          <>
            <div className="lift-head">
              <span>{children}</span>
              <LiftMax {...effort.max} />
            </div>
            <SetLines sets={effort.sets} />
          </>
        )}
      </div>
    </li>
  );
}
