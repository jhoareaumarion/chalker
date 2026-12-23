/** The time in a zone of the heart rate. */
export interface ZoneTime {
  zone: 1 | 2 | 3 | 4 | 5;
  /** Its bounds: « 114–132 ». */
  range: string;
  /** « 21 min ». */
  time: string;
  /** The length of its bar, in % of the longest. */
  share: number;
}

/** The time in each zone, one line each. The screen puts zone 5 first. */
export function ZoneList({ zones, labelledBy }: { zones: readonly ZoneTime[]; labelledBy: string }) {
  return (
    <ul className="zone-list" aria-labelledby={labelledBy}>
      {zones.map(({ zone, range, time, share }) => (
        <li key={zone}>
          <span className="zone-name">
            <strong>{`Z${zone}`}</strong> <span className="muted">{range}</span>
          </span>
          <svg
            className="zone-bar"
            viewBox="0 0 100 10"
            preserveAspectRatio="none"
            aria-hidden="true"
            focusable="false"
          >
            <rect className={`hr-bar-${zone}`} x="0" y="0" width={share} height="10" rx="2" />
          </svg>
          <span className="num">{time}</span>
        </li>
      ))}
    </ul>
  );
}
