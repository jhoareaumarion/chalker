import { useId } from "react";

export interface RatioSeriesProps {
  /** « 1RM ». */
  name: string;
  records: readonly {
    /** « 12 juin 2026 · 115 kg ». */
    record: string;
    /** « 1,34 × ton poids ». */
    ratio: string;
    /** « (85,9 kg) ». */
    weight: string;
  }[];
}

/** The records of one rep count against the weight of the athlete, the oldest first. */
export function RatioSeries({ name, records }: RatioSeriesProps) {
  const id = useId();
  return (
    <>
      <h4 className="eyebrow" id={id}>
        {name}
      </h4>
      <ul className="ratio-series" aria-labelledby={id}>
        {records.map(({ record, ratio, weight }) => (
          <li key={record}>
            <span className="num">{record}</span>{" "}
            <span className="num">
              <strong>{ratio}</strong> <span className="muted small">{weight}</span>
            </span>
          </li>
        ))}
      </ul>
    </>
  );
}
