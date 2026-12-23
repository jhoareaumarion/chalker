import { Icon } from "./Icon";
import { type PrTry, PrTryCounts } from "./PrTryCounts";

export interface PrTrySavedProps {
  href: string;
  /** « Nouveau PR à tenter : Back squat ». */
  title: string;
  tries: readonly PrTry[];
  source: string;
}

/** After a session is saved: one of its sets says that a record can be beaten. */
export function PrTrySaved({ href, title, tries, source }: PrTrySavedProps) {
  return (
    <a className="card card-link row pr-try-saved" href={href}>
      <Icon name="i-target" />
      <span className="row-main">
        <span className="row-title">{title}</span>
        <PrTryCounts tries={tries} />
        <span className="muted small">{source}</span>
      </span>
      <Icon name="i-chevron" />
    </a>
  );
}
