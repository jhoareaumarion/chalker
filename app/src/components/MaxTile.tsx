import { LiftPictogram } from "./LiftPictogram";
import { PrCell, type PrCellProps } from "./PrCell";

/** A lift and one of its records: an item of Picks. */
export function MaxTile({ lift, record }: { lift: string; record: PrCellProps }) {
  return (
    <li>
      <div className="card level-tile">
        <LiftPictogram lift={lift} />
        <span className="level-tile-name">{lift}</span>
        <dl>
          <PrCell {...record} />
        </dl>
      </div>
    </li>
  );
}
