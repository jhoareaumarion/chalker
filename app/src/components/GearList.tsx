import type { ReactNode } from "react";

export interface Gear {
  /** « 2 × 20 kg ». */
  name: string;
  /** An EquipmentPictogram. */
  picture: ReactNode;
  /** « 1 par côté ». */
  note?: string;
}

/** What a session needs, as small tiles. */
export function GearList({ gears }: { gears: readonly Gear[] }) {
  return (
    <ul className="gears">
      {gears.map(({ name, picture, note }) => (
        <li key={name} className="gear">
          {picture}
          <span className="gear-name num">{name}</span>
          {note && (
            <>
              {" "}
              <span className="gear-note">{note}</span>
            </>
          )}
        </li>
      ))}
    </ul>
  );
}
