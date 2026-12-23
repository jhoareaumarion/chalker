export interface ZoneBarProps {
  /** For a screen reader: « Zone 1 13 min, zone 2 21 min… ». */
  name: string;
  /** From zone 1; the ones without a minute are left out. */
  zones: readonly { zone: 1 | 2 | 3 | 4 | 5; minutes: number }[];
}

/** The same in one bar, on the card of a session. */
export function ZoneBar({ name, zones }: ZoneBarProps) {
  const total = zones.reduce((sum, { minutes }) => sum + minutes, 0);
  return (
    <div>
      <svg
        className="zone-bar zone-stack"
        viewBox={`0 0 ${total} 10`}
        preserveAspectRatio="none"
        role="img"
        aria-label={name}
      >
        <title>{name}</title>
        {zones.map(({ zone, minutes }, at) => (
          <rect
            key={zone}
            className={`hr-bar-${zone}`}
            x={zones.slice(0, at).reduce((sum, before) => sum + before.minutes, 0)}
            y="0"
            width={minutes}
            height="10"
          />
        ))}
      </svg>
      <p className="zone-legend num" aria-hidden="true">
        {zones.map(({ zone, minutes }) => (
          <span key={zone} className="zone-key">
            <span className={`zone-sw zone-sw-${zone}`} />
            {`Z${zone}\u202f${minutes}′`}
          </span>
        ))}
      </p>
    </div>
  );
}
