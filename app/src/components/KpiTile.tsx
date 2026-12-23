import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";
import { StretchedLink } from "./StretchedLink";

export interface KpiTileProps {
  href: string;
  /** « Séances ». */
  label: string;
  /** The whole tile in words, for a screen reader: « Séances : 1 sur 3 cette semaine… ». */
  name: string;
  /** « 1 240 », or « — » without a value. */
  value: string;
  unit?: string;
  /** What it is compared with, or why there is no value. */
  note: string;
  /** « Atteint ». */
  reached?: string;
  /** The colour of what is measured; none for the sessions. */
  measure?: keyof typeof measures;
  /** Its Gauge or its chart. */
  children?: ReactNode;
}

const measures = { load: "kpi-c-load", nights: "prep-c-hrv", sleep: "prep-c-sleep" };

/** One figure that leads to where it is explained: an item of a <ul className="kpi-grid">. */
export function KpiTile({ href, label, name, value, unit, note, reached, measure, children }: KpiTileProps) {
  return (
    <li className={classes("card card-link kpi", measure && measures[measure])}>
      <h3 className="kpi-label">
        <StretchedLink href={href} name={name}>
          {measure && <span className="kpi-dot" aria-hidden="true" />}
          {label}
        </StretchedLink>
        <Icon name="i-chevron" className="kpi-chev" />
      </h3>
      <p className="kpi-value num">
        {value}
        {unit && (
          <>
            {" "}
            <small>{unit}</small>
          </>
        )}
        {reached && (
          <>
            {" "}
            <span className="tag kpi-tag">
              <Icon name="i-check" small /> {reached}
            </span>
          </>
        )}
      </p>
      <p className="kpi-sub small muted num">{note}</p>
      {children}
    </li>
  );
}
