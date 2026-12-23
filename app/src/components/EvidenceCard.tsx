export interface EvidenceLink {
  movement: string;
  /** Its level and its grade: « Principal · Déduction anatomique ». */
  detail: string;
}

/** A skill and the movements that prepare it, folded unless `open`. */
export function EvidenceCard({
  skill,
  links,
  open,
}: {
  skill: string;
  links: readonly EvidenceLink[];
  open?: boolean;
}) {
  return (
    <details className="card ev-sk" open={open}>
      <summary>{skill}</summary>
      <ul className="ev-links">
        {links.map(({ movement, detail }) => (
          <li key={movement}>
            {movement}
            <span className="meta">{detail}</span>
          </li>
        ))}
      </ul>
    </details>
  );
}
