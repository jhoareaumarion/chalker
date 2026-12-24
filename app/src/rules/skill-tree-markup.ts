import { type Skill, type SkillCatalogue, type SkillState, skillFull } from "./skill-catalogue";
import { type SkillProgress, skillProgressLevelOf, skillProgressStateOf } from "./skill-progress";
import { type SkillWords, skillTextLongGoal, skillTextSet, skillTextShortGoal, skillTextState } from "./skill-text";
import { type SkillLink, type SkillNode, skillTreeLayoutRanks, skillTreeLayoutSkillset } from "./skill-tree-layout";

// SkillTreeMarkup.cs and TreeModel: what the drawing of the tree holds and where, in the units of the SVG. The
// declaration mode of the first arrival is not here: it comes with its page.

export const SKILL_TREE_NODE_WIDTH = 98;
export const SKILL_TREE_NODE_HEIGHT = 108;
const COLUMN_PITCH = SKILL_TREE_NODE_WIDTH + 5;
const ROW_PITCH = SKILL_TREE_NODE_HEIGHT + 32;
/** The width of one skillset: it never scrolls sideways on a phone. */
const SKILLSET_WIDTH = 320;
const HEADER_HEIGHT = 64;
const SKILLSET_MIN_WIDTH = 144;
const SKILLSET_GAP = 30;

/** A line of text in a node: its name, then its goal, or the skillset of a reference. */
export interface SkillTreeLine {
  readonly text: string;
  readonly kind: "name" | "goal" | "ref";
  readonly y: number;
}

export interface SkillTreeBox {
  readonly skillset: string;
  readonly state: SkillState;
  readonly isReference: boolean;
  readonly x: number;
  readonly y: number;
  /** « /skills/ring-row », or the tree of its skillset for a reference. */
  readonly href: string;
  /** What a screen reader says. */
  readonly name: string;
  /** The best set of a started skill, and how much of its ring is filled, out of 100. */
  readonly started: { readonly level: number; readonly arc: number } | null;
  readonly lines: readonly SkillTreeLine[];
}

export interface SkillTreeEdge {
  /** The `d` of the line, from the easier skill down to the harder one. */
  readonly path: string;
  /** The `points` of its arrow. */
  readonly arrow: string;
  /** The easier skill is not achieved: the line is dashed. */
  readonly pending: boolean;
}

/** The name of a skillset over its column, in the drawing of all of them. */
export interface SkillTreeHeader {
  readonly skillset: string;
  readonly x: number;
  readonly width: number;
  readonly name: string;
  readonly count: string;
}

export interface SkillTreeDrawing {
  readonly width: number;
  readonly height: number;
  readonly title: string;
  readonly headers: readonly SkillTreeHeader[];
  readonly edges: readonly SkillTreeEdge[];
  readonly boxes: readonly SkillTreeBox[];
}

/** How far the athlete is in each skillset, for the picker above the tree. */
export const skillTreeCounts = (catalogue: SkillCatalogue, progress: SkillProgress) =>
  catalogue.skillsets.map(({ key, skills }) => ({
    key,
    achieved: skills.filter((s) => progress.achieved.has(s.key)).length,
    total: skills.length,
    started: skills.filter((s) => progress.started.has(s.key)).length,
  }));

interface Placed {
  readonly node: SkillNode;
  readonly x: number;
  readonly y: number;
}

/** One skillset, with the skills of other skillsets it links to. */
export function skillTreeMarkupSkillset(
  catalogue: SkillCatalogue,
  progress: SkillProgress,
  skillset: string,
  text: SkillWords,
): SkillTreeDrawing {
  const { nodes, links } = skillTreeLayoutSkillset(catalogue, skillset);
  const columns = Math.max(...nodes.map((n) => n.column)) + 1;
  const left = Math.trunc((SKILLSET_WIDTH - (columns * COLUMN_PITCH - (COLUMN_PITCH - SKILL_TREE_NODE_WIDTH))) / 2) + 2;
  const placed = nodes.map((node) => ({ node, x: left + node.column * COLUMN_PITCH, y: 8 + node.row * ROW_PITCH }));
  const title = text("Tree.SkillsetTitle", text(`Skillset.${skillset}`));
  return drawing(SKILLSET_WIDTH, title, [], placed, links, progress, text);
}

/** Every skillset side by side, for a wide screen. */
export function skillTreeMarkupAll(
  catalogue: SkillCatalogue,
  progress: SkillProgress,
  text: SkillWords,
): SkillTreeDrawing {
  const ranks = skillTreeLayoutRanks(catalogue);
  const rank = ({ key }: Skill) => ranks[key] ?? 0;
  const placed: Placed[] = [];
  const headers: SkillTreeHeader[] = [];
  let x = 16;
  for (const { key, skills } of catalogue.skillsets) {
    const columns = Math.max(...skills.map((s) => s.column)) + 1;
    const used = columns * COLUMN_PITCH - (COLUMN_PITCH - SKILL_TREE_NODE_WIDTH);
    const width = Math.max(used, SKILLSET_MIN_WIDTH);
    for (const skill of skills) {
      placed.push({
        node: { skill, column: skill.column, row: rank(skill), isReference: false },
        x: x + Math.trunc((width - used) / 2) + skill.column * COLUMN_PITCH,
        y: HEADER_HEIGHT + rank(skill) * ROW_PITCH,
      });
    }
    const achieved = skills.filter((s) => progress.achieved.has(s.key)).length;
    headers.push({
      skillset: key,
      x,
      width,
      name: text(`Skillset.${key}`),
      count: text("Tree.Count", String(achieved), String(skills.length)),
    });
    x += width + SKILLSET_GAP;
  }
  const links = catalogue.all.flatMap((s) => s.requires.map((from) => ({ from, to: s.key })));
  const title = text("Tree.AllTitle", String(catalogue.all.length));
  return drawing(x - SKILLSET_GAP + 16, title, headers, placed, links, progress, text);
}

function drawing(
  width: number,
  title: string,
  headers: readonly SkillTreeHeader[],
  placed: readonly Placed[],
  links: readonly SkillLink[],
  progress: SkillProgress,
  text: SkillWords,
): SkillTreeDrawing {
  const byKey = new Map(placed.map((p) => [p.node.skill.key, p]));
  const at = (key: string) => byKey.get(key) as Placed;
  const edges = links.map(({ from, to }) => {
    const child = at(to);
    const x = child.x + SKILL_TREE_NODE_WIDTH / 2;
    return {
      path: route(at(from), child, placed),
      arrow: `${x - 6},${child.y - 6} ${x + 6},${child.y - 6} ${x},${child.y}`,
      pending: !progress.achieved.has(from),
    };
  });
  return {
    width,
    height: Math.max(...placed.map((p) => p.y)) + SKILL_TREE_NODE_HEIGHT + 8,
    title,
    headers,
    edges,
    boxes: placed.map((p) => box(p, progress, text)),
  };
}

/**
 * Down from the easier skill to the harder one. A column with a node in the way is avoided: the line turns right under
 * the easier skill, or goes round by the gutter on its left.
 */
function route(from: Placed, to: Placed, placed: readonly Placed[]): string {
  const [x1, y1] = [from.x + SKILL_TREE_NODE_WIDTH / 2, from.y + SKILL_TREE_NODE_HEIGHT];
  const [x2, y2] = [to.x + SKILL_TREE_NODE_WIDTH / 2, to.y];
  const clear = (left: number) => !placed.some((b) => b.x === left && b.y > from.y && b.y < to.y);
  const path =
    x1 === x2 && clear(from.x)
      ? `V${y2 - 6}`
      : x1 !== x2 && clear(from.x)
        ? `V${y2 - 16} H${x2} V${y2 - 6}`
        : x1 !== x2 && clear(to.x)
          ? `V${y1 + 16} H${x2} V${y2 - 6}`
          : `V${y1 + 8} H${from.x - 6} V${y2 - 16} H${x2} V${y2 - 6}`;
  return `M${x1} ${y1} ${path}`;
}

function box({ node, x, y }: Placed, progress: SkillProgress, text: SkillWords): SkillTreeBox {
  const { skill, isReference } = node;
  const state = skillProgressStateOf(progress, skill);
  const level = skillProgressLevelOf(progress, skill);
  const started = state === "firstRep" || state === "inProgress";
  let name = `${skill.name}\u00a0: ${skillTextState(skill, state, text)}`;
  if (started) {
    name += `, ${text("Tree.LevelOf", String(level), skillTextSet(skill, skillFull(skill), text))}`;
  }

  let href = `/skills/${skill.key}`;
  // The line under the name: the goal, or for a reference the skillset it belongs to.
  let note: Omit<SkillTreeLine, "y"> | null = skill.goal && {
    text: skillTextShortGoal(skill.goal, text),
    kind: "goal",
  };
  if (isReference) {
    href = `/skills/tree/${skill.skillset}`;
    name = text("Tree.Reference", name, text(`Skillset.${skill.skillset}`));
    note = { text: `→ ${text(`Tree.Short.${skill.skillset}`)}`, kind: "ref" };
  } else if (skill.goal && !started) {
    name += `, ${skillTextLongGoal(skill.goal, text)}`;
  }

  const names = skillTreeMarkupWrap(skill.name).map((line) => ({ text: line, kind: "name" as const }));
  const lines = note ? [...names, note] : names;
  const first = y + 69 - ((lines.length - 1) * 15) / 2;
  return {
    skillset: skill.skillset,
    state,
    isReference,
    x,
    y,
    href,
    name,
    started:
      started && level !== null
        ? { level, arc: Math.trunc((skill.levels.filter((l) => l <= level).length * 100) / skill.levels.length) }
        : null,
    lines: lines.map((line, i) => ({ ...line, y: first + i * 15 })),
  };
}

/** Lines of at most 12 characters, cut at spaces and after hyphens; a longer word stays whole. */
export function skillTreeMarkupWrap(name: string): readonly string[] {
  const lines: string[] = [];
  for (const [word] of name.matchAll(/[^ -]+(-(?=[^ \t\n\v\f\r\u0085\p{Z}]))? ?|-/gu)) {
    const last = lines.at(-1);
    if (last !== undefined && (last + word).trimEnd().length <= 12) lines[lines.length - 1] = last + word;
    else lines.push(word);
  }
  return lines.map((line) => line.trimEnd());
}
