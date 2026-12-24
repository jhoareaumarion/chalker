import { Icon } from "./Icon";
import { type MuscleIntensities, MuscleMap } from "./MuscleMap";
import { StretchedLink } from "./StretchedLink";
import { Tag } from "./Tag";

export interface MusclesTileProps {
  href: string;
  /** « Muscles ». */
  label: string;
  /** For a screen reader: « Muscles. Voir le bilan musculaire ». */
  name: string;
  /** « Provisoire ». */
  tag?: string;
  /** The muscles to strengthen; none without enough sessions. */
  priority?: {
    muscles: MuscleIntensities;
    /** « À renforcer ». */
    title: string;
  };
  /** « Ischio-jambiers, mollets », or what to do to have a review. */
  text: string;
  /** « +1 ». */
  more?: string;
  /** « Une suggestion, pas une mesure. ». */
  note?: string;
}

/** The muscles to strengthen next: an item of a <ul className="kpi-grid">. */
export function MusclesTile({ href, label, name, tag, priority, text, more, note }: MusclesTileProps) {
  return (
    <li className="card card-link kpi">
      <h3 className="kpi-label">
        <StretchedLink href={href} name={name}>
          {label}
          {tag && (
            <>
              {" "}
              <Tag>{tag}</Tag>
            </>
          )}
        </StretchedLink>
        <Icon name="i-chevron" className="kpi-chev" />
      </h3>
      {priority && (
        <>
          <MuscleMap muscles={priority.muscles} palette="priority" size="tile" />
          <p className="kpi-sub small muted">{priority.title}</p>
        </>
      )}
      <p className="prog-names">
        {text}
        {more && (
          <>
            {" "}
            <span className="muted">{more}</span>
          </>
        )}
      </p>
      {note && <p className="kpi-sub small muted prog-note">{note}</p>}
    </li>
  );
}
