import { Fragment } from "react";
import { classes } from "./classes";

/** The height and the width of each plate that is drawn. */
const PLATES: Readonly<Record<string, readonly [number, number]>> = {
  "25": [88, 20],
  "20": [82, 18],
  "15": [74, 16],
  "10": [64, 14],
  "5": [46, 11],
  "2.5": [36, 9],
  "1.25": [28, 8],
};

/** What the sleeves hold: five plates of 20 kg. They lengthen for more. */
const STACK = 110;

export interface LoadedBarProps {
  /** The plates of one side, in kg. */
  side: readonly number[];
  /** « 25 + 15 + 2,5 par côté »: read in place of the drawing, and written when there is no plate to draw. */
  name: string;
}

/**
 * The loaded bar: the same plates on each side, the heaviest against the collar. One of 10 kg and more is filled and has
 * its weight inside; a small one is outlined, its weight underneath.
 */
export function LoadedBar({ side, name }: LoadedBarProps) {
  if (side.length === 0) return <p className="run-plates">{name}</p>;
  const plates = side
    .toSorted((a, b) => b - a)
    .map((kg) => {
      const [height, width] = PLATES[String(kg)] ?? [0, 0];
      return { kg, height, width };
    });
  const sleeve = Math.max(
    STACK,
    plates.reduce((sum, { width }) => sum + width + 2, 0),
  );
  const width = 160 + 2 * sleeve;
  const inner = 8 + sleeve;
  const outer = width - inner;
  let past = 1;
  let small = 0;
  const drawn = plates.map((plate) => {
    const place = {
      ...plate,
      right: outer + past,
      left: inner - past - plate.width,
      small: plate.kg < 10 ? small++ : null,
    };
    past += plate.width + 2;
    return place;
  });
  return (
    <div className="run-plates">
      <svg viewBox={`0 0 ${width} ${small > 0 ? 122 : 98}`} role="img" aria-label={name}>
        <line className="bb-sleeve" x1="4" y1="50" x2={inner} y2="50" />
        <line className="bb-sleeve" x1={outer} y1="50" x2={width - 4} y2="50" />
        <line className="bb-grip" x1={inner + 6} y1="50" x2={outer - 6} y2="50" />
        <rect className="bb-collar" x={inner} y="41" width="6" height="18" rx="1" />
        <rect className="bb-collar" x={outer - 6} y="41" width="6" height="18" rx="1" />
        {drawn.map((plate) =>
          [plate.right, plate.left].map((x) => (
            <Fragment key={x}>
              <Plate {...plate} x={x} />
            </Fragment>
          )),
        )}
      </svg>
    </div>
  );
}

interface Plate {
  kg: number;
  height: number;
  width: number;
  x: number;
  /** Its place among the small ones, whose weights are written on two lines in turn. */
  small: number | null;
}

function Plate({ kg, height, width, x, small }: Plate) {
  const centre = x + width / 2;
  const weight = String(kg).replace(".", ",");
  return (
    <>
      <rect
        className={classes("bb-plate", small !== null && "bb-change")}
        x={x}
        y={50 - height / 2}
        width={width}
        height={height}
        rx="2"
      />
      {small === null ? (
        <text
          className="bb-in"
          x={centre}
          y="50"
          transform={`rotate(-90 ${centre} 50)`}
          textAnchor="middle"
          dominantBaseline="central"
        >
          {weight}
        </text>
      ) : (
        <text className="bb-kg" x={centre} y={102 + (small % 2) * 14} textAnchor="middle">
          {weight}
        </text>
      )}
    </>
  );
}
