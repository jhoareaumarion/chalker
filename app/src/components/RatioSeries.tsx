import { useId } from "react";

export interface RatioSeriesProps {
  /** « 1RM ». */
  name: string;
  /** The level of the name: 4 under a title of level 3, 3 under one of level 2. */
  level?: 3 | 4;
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
export function RatioSeries({ name, level = 4, records }: RatioSeriesProps) {
  const id = useId();
  const Name = `h${level}` as const;
  return (
    <>
      <Name className="eyebrow" id={id}>
        {name}
      </Name>
      <ul className="ratio-series" aria-labelledby={id}>
        {records.map(({ record, ratio, weight }, i) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two records of a day at the same load read the same.
          <li key={i}>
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
