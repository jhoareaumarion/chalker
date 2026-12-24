import type { PlanAsked } from "../../data/plan";

// The addresses of the Renfo for skills. What is chosen travels in them, as on the site: the skills, the place, and the
// type of each skill, « auto » for the one that Chalker proposes.

/** The choice of the skillsets, then of the skills and of the place. */
export const RENFO_CHOICE = "/skills/renfo";

export const PROPOSAL = "/sessions/plan/skills/:skills/:area/:types";
export const TYPES = "/sessions/plan/types/:skills/:area/:types";

type Asked = Pick<PlanAsked, "skills" | "types" | "area">;

const NONE = "none";
const AUTO = "auto";

const chosen = ({ skills, types, area }: Asked) =>
  [skills.join(","), area ?? NONE, skills.map((key) => types[key] ?? AUTO).join(",")].join("/");

export const proposalAddress = (asked: Asked) => `/sessions/plan/skills/${chosen(asked)}`;
export const planTypesAddress = (asked: Asked) => `/sessions/plan/types/${chosen(asked)}`;

/** What an address asks for. */
export function askedBy(slots: { skills: string; area: string; types: string }): PlanAsked {
  const [skills, types] = [slots.skills.split(","), slots.types.split(",")];
  const typed = skills.flatMap((key, i) => {
    const type = types[i];
    return type === undefined || type === AUTO ? [] : [[key, type] as const];
  });
  return { skills, types: Object.fromEntries(typed), lifts: [], area: slots.area === NONE ? null : slots.area };
}
