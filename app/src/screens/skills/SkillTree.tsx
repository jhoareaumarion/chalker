import { useId } from "react";
import { classes } from "../../components/classes";
import { type Skillset, skillsetClass } from "../../components/skillset";
import {
  SKILL_TREE_NODE_HEIGHT,
  SKILL_TREE_NODE_WIDTH,
  type SkillTreeBox,
  type SkillTreeDrawing,
} from "../../rules/skill-tree-markup";
import { drawnState } from "./texts";

/** The skill tree as SVG with links: what the rule places is drawn here, the colours come from the stylesheet. */
export function SkillTree({ drawing }: { drawing: SkillTreeDrawing }) {
  const { width, height, title, headers, edges, boxes } = drawing;
  const id = useId();
  return (
    <svg
      className="tree"
      xmlns="http://www.w3.org/2000/svg"
      width={width}
      height={height}
      viewBox={`0 0 ${width} ${height}`}
      aria-labelledby={id}
    >
      <title id={id}>{title}</title>
      {headers.map(({ skillset, x, width: wide, name, count }) => (
        <g key={skillset} data-skillset={skillset} className={skillsetClass(skillset as Skillset)}>
          <text className="fam-label" x={x} y={22}>
            {name}
          </text>
          <text className="fam-count" x={x} y={42}>
            {count}
          </text>
          <line className="fam-rule" x1={x} y1={52} x2={x + wide} y2={52} />
        </g>
      ))}
      {/* biome-ignore lint/a11y/noAriaHiddenOnFocusable: it holds lines only, nothing to focus. */}
      <g aria-hidden="true">
        {edges.map(({ path, arrow, pending }) => (
          <g key={`${path} ${arrow}`}>
            <path className={classes("edge", pending && "is-pending")} d={path} />
            <polygon className={classes("arrow", pending && "is-pending")} points={arrow} />
          </g>
        ))}
      </g>
      {boxes.map((box) => (
        <Box key={`${box.x} ${box.y}`} box={box} />
      ))}
    </svg>
  );
}

function Box({ box }: { box: SkillTreeBox }) {
  const { skillset, state, isReference, x, y, href, name, lines } = box;
  const centre = x + SKILL_TREE_NODE_WIDTH / 2;
  return (
    <a
      className={classes(
        "node",
        skillsetClass(skillset as Skillset),
        `is-${drawnState(state)}`,
        isReference && "is-ref",
      )}
      href={`#${href}`}
      aria-label={name}
    >
      <rect x={x} y={y} width={SKILL_TREE_NODE_WIDTH} height={SKILL_TREE_NODE_HEIGHT} rx={10} />
      <Glyph box={box} x={centre} y={y + 18} />
      {lines.map((line) => (
        <text
          key={line.y}
          className={line.kind === "name" ? undefined : line.kind}
          x={centre}
          y={line.y}
          textAnchor="middle"
        >
          {line.text}
        </text>
      ))}
    </a>
  );
}

/** A started skill writes its best set, in a ring filled by the rank of that level. */
function Glyph({ box: { state, started }, x, y }: { box: SkillTreeBox; x: number; y: number }) {
  if (state === "achieved") {
    return (
      <>
        <circle className="glyph-bg" cx={x} cy={y} r={11} />
        <path className="glyph" d={`M${x - 5} ${y + 0.5}l3.5 3.5 6.5 -7`} />
      </>
    );
  }
  if (started) {
    return (
      <>
        <circle className="glyph-bg" cx={x} cy={y} r={10} />
        <circle
          className="glyph-arc"
          cx={x}
          cy={y}
          r={10}
          pathLength={100}
          strokeDasharray={`${started.arc} 100`}
          transform={`rotate(-90 ${x} ${y})`}
        />
        <text className="lv-glyph" x={x} y={y + 4} textAnchor="middle">
          {started.level}
        </text>
      </>
    );
  }
  if (state === "available") {
    return (
      <>
        <circle className="glyph-bg" cx={x} cy={y} r={10} />
        <circle className="glyph-dot" cx={x} cy={y} r={3.5} />
      </>
    );
  }
  return (
    <>
      <rect className="glyph" x={x - 7} y={y - 1} width={14} height={10} rx={2} />
      <path className="glyph" d={`M${x - 4} ${y - 1}v-3a4 4 0 0 1 8 0v3`} />
    </>
  );
}
