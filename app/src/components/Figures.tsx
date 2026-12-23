export interface Figure {
  /** « Charge ». */
  term: string;
  value: string;
  unit?: string;
  hint?: string;
}

/** The numbers of a session or of a week, large, two on a line. */
export function Figures({ items }: { items: readonly Figure[] }) {
  return (
    <dl className="watch-figures">
      {items.map(({ term, value, unit, hint }) => (
        <div key={term}>
          <dt>{term}</dt>
          <dd>
            <span className="watch-big num">{value}</span>
            {unit && ` ${unit}`}
          </dd>
          {hint && <dd className="hint">{hint}</dd>}
        </div>
      ))}
    </dl>
  );
}
