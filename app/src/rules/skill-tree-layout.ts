import { type Skill, type SkillCatalogue, skillCatalogueGet, skillCatalogueLeadsTo } from "./skill-catalogue";

// SkillTreeLayout.cs: where the tree draws each skill, easier above harder.

/** A skill at a cell of a drawing. A reference is a skill of another skillset, drawn to carry a link. */
export interface SkillNode {
  readonly skill: Skill;
  readonly column: number;
  readonly row: number;
  readonly isReference: boolean;
}

/** A line from a skill to one that comes after it, both by key. */
export interface SkillLink {
  readonly from: string;
  readonly to: string;
}

export interface SkillDrawing {
  readonly nodes: readonly SkillNode[];
  readonly links: readonly SkillLink[];
}

/** The columns a phone fits. */
export const SKILL_TREE_LAYOUT_MAX_COLUMNS = 3;

/** One skillset, with the skills of other skillsets it links to as references. */
export function skillTreeLayoutSkillset(catalogue: SkillCatalogue, skillset: string): SkillDrawing {
  const members = catalogue.skillsets.find((f) => f.key === skillset)?.skills;
  if (!members) throw new RangeError(`"${skillset}" is not a skillset`);
  const rows = rowsOf(catalogue, members, (s) => s.skillset === skillset);
  const nodes: SkillNode[] = members.map((skill) => ({
    skill,
    column: skill.column,
    row: rows.get(skill.key) ?? 0,
    isReference: false,
  }));
  const links: SkillLink[] = [];

  // A row above (a prerequisite) or below (a follower) the member, in the free column nearest to it.
  function refer(other: Skill, member: Skill, offset: number) {
    if (other.skillset === skillset || nodes.some((n) => n.skill.key === other.key)) return;
    const row = (rows.get(member.key) ?? 0) + offset;
    const [column = 0] = Array.from({ length: SKILL_TREE_LAYOUT_MAX_COLUMNS + 1 }, (_, c) => c)
      .filter((c) => !nodes.some((n) => n.row === row && n.column === c))
      .sort((a, b) => Math.abs(a - member.column) - Math.abs(b - member.column) || a - b);
    nodes.push({ skill: other, column, row, isReference: true });
  }

  for (const skill of members) {
    for (const key of skill.requires) {
      refer(skillCatalogueGet(catalogue, key), skill, -1);
      links.push({ from: key, to: skill.key });
    }
    for (const next of skillCatalogueLeadsTo(catalogue, skill.key).filter((n) => n.skillset !== skillset)) {
      refer(next, skill, 1);
      links.push({ from: skill.key, to: next.key });
    }
  }
  return { nodes, links };
}

/** The row of every skill, by key, in the drawing of all skillsets. */
export const skillTreeLayoutRanks = (catalogue: SkillCatalogue): Readonly<Record<string, number>> =>
  Object.fromEntries(rowsOf(catalogue, catalogue.all, () => true));

/** Why the tree cannot be drawn, in English: the check of the seed. Empty when it can. */
export function skillTreeLayoutProblems(catalogue: SkillCatalogue): readonly string[] {
  return catalogue.skillsets.flatMap(({ key: skillset }) => {
    const { nodes, links } = skillTreeLayoutSkillset(catalogue, skillset);
    const rows = new Map(nodes.map((n) => [n.skill.key, n.row]));
    const cells = new Map<string, SkillNode[]>();
    for (const node of nodes) {
      const cell = `${node.column}, ${node.row}`;
      cells.set(cell, [...(cells.get(cell) ?? []), node]);
    }
    return [
      ...nodes
        .filter((n) => n.column < 0 || n.column >= SKILL_TREE_LAYOUT_MAX_COLUMNS || n.row < 0)
        .map(
          (n) =>
            `'${n.skill.key}': it does not fit the ${SKILL_TREE_LAYOUT_MAX_COLUMNS} columns of skillset '${skillset}'.`,
        ),
      ...[...cells.values()]
        .filter((cell) => cell.length > 1)
        .map((cell) => `'${cell.at(-1)?.skill.key}': the place is taken by '${cell[0]?.skill.key}'.`),
      ...links
        .filter(({ from, to }) => (rows.get(from) ?? 0) >= (rows.get(to) ?? 0))
        .map(({ from, to }) => `'${to}': it is not below its prerequisite '${from}'.`),
    ];
  });
}

/** The longest chain of counted prerequisites above each skill, or its own lower row. */
function rowsOf(catalogue: SkillCatalogue, skills: readonly Skill[], counted: (skill: Skill) => boolean) {
  const rows = new Map<string, number>();
  function rowOf(skill: Skill): number {
    const known = rows.get(skill.key);
    if (known !== undefined) return known;
    const above = skill.requires.map((key) => skillCatalogueGet(catalogue, key)).filter(counted);
    const row = Math.max(0, skill.row ?? 0, ...above.map((p) => rowOf(p) + 1));
    rows.set(skill.key, row);
    return row;
  }
  for (const skill of skills) rowOf(skill);
  return rows;
}
