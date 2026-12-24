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

// The addresses of what is planned around lifts. The lifts travel in them, in the order of the tiles.

/** The picker of a PR session; « /prs/session/<lift>/<reps> » opens with a lift ticked. */
export const PR_CHOICE = "/prs/session";
export const PR_CHOICE_OF = "/prs/session/:lift/:reps";
export const LIFTS_CHOICE = "/prs/renfo";

export const PR_PROPOSAL = "/sessions/plan/pr/:picks";
export const LIFTS_PROPOSAL = "/sessions/plan/lifts/:ids";

export const prChoiceAddress = (liftId: string, reps: number) => `${PR_CHOICE}/${liftId}/${reps}`;

export interface LiftPicked {
  readonly movementId: string;
  readonly reps: number;
}

export const picksText = (picks: readonly LiftPicked[]) => picks.map((p) => `${p.movementId}.${p.reps}`);
export const picksOf = (texts: readonly string[]): readonly LiftPicked[] =>
  texts.map((text) => {
    const [movementId = "", reps] = text.split(".");
    return { movementId, reps: Number(reps) };
  });

export const prProposalAddress = (picks: readonly LiftPicked[]) => `/sessions/plan/pr/${picksText(picks).join(",")}`;
export const liftsProposalAddress = (ids: readonly string[]) => `/sessions/plan/lifts/${ids.join(",")}`;
