import { Icon } from "./Icon";
import { LiftPictogram } from "./LiftPictogram";
import { PrCell, type PrCellProps } from "./PrCell";
import { StretchedLink } from "./StretchedLink";

export interface LiftRowProps {
  href: string;
  /** « Back squat ». */
  lift: string;
  records: readonly PrCellProps[];
  /** The set an estimate comes from: « D’après 5 × 95 kg, For Time du 21 déc. ». */
  source?: string;
}

/** A lift and its records: an item of LiftGroup. */
export function LiftRow({ href, lift, records, source }: LiftRowProps) {
  return (
    <li className="card-link lift-row">
      <h3 className="item-title item-title-split item-title-picto">
        <LiftPictogram lift={lift} />
        <StretchedLink href={href}>{lift}</StretchedLink>
        <Icon name="i-chevron" />
      </h3>
      <dl className="pr-grid">
        {records.map((record) => (
          <PrCell key={record.reps} {...record} />
        ))}
      </dl>
      {source && (
        <p className="muted small pr-try-source">
          <span aria-hidden="true">{"≈"}</span> {source}
        </p>
      )}
    </li>
  );
}
