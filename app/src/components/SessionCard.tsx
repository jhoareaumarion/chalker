import type { ReactNode } from "react";
import { trainingTexts } from "../texts/texts";
import { classes } from "./classes";
import { Icon } from "./Icon";
import { StretchedLink } from "./StretchedLink";
import { Tag } from "./Tag";

export interface SessionCardProps {
  href: string;
  /** « Force 10′ + AMRAP 12′ ». */
  title: string;
  /** Read by a screen reader after the title; the list shows it above the cards: « Jeu. 3 déc. 2026 ». */
  day: string;
  level?: "h2" | "h3";
  planned?: boolean;
  /** A benchmark was changed: « modifié ». */
  modified?: boolean;
  /** The watch it comes from: « Polar Vantage V3 ». */
  source?: string;
  /** Another tag, before « Planifiée ». */
  tag?: ReactNode;
  /** The ScoreBand. */
  band?: ReactNode;
  /** A PartTiles for each part. */
  children?: ReactNode;
}

/** A session in a list: the whole card leads to its page. An item of a <ul>. */
export function SessionCard(props: SessionCardProps) {
  const { href, title, day, level: Level = "h3", planned, modified, source, tag, band, children } = props;
  const heading = (
    <Level className="item-title">
      <StretchedLink href={href}>
        {title}
        <span className="visually-hidden">
          {`, ${day}`}
          {modified && `, ${trainingTexts("Modified")}`}
        </span>
      </StretchedLink>
    </Level>
  );
  return (
    <li className={classes("card card-link session-fold", planned && "planned")}>
      <div className="session-head">
        {source ? (
          <div className="row-main">
            {heading}
            <p className="muted small data-source">{source}</p>
          </div>
        ) : (
          heading
        )}
        {modified && <Tag look="modified">{trainingTexts("Modified")}</Tag>}
        {tag}
        {planned && <Tag>{trainingTexts("Planned")}</Tag>}
        <Icon name="i-chevron" className="session-head-chev" />
      </div>
      {band}
      {children && <div className="session-fold-lines">{children}</div>}
    </li>
  );
}
