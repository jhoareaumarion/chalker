import { newAthlete } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import type { Movement } from "../../src/rules/movement";
import { movementCatalogueFind } from "../../src/rules/movement-catalogue";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { placeCatalogueFindArea } from "../../src/rules/place-catalogue-rules";
import { planCanDraw, planDraw } from "../../src/rules/plan-draw";
import { type PlannedLoad, planBarbellKg, planHold, planHoldOf, planLoad } from "../../src/rules/plan-loads";
import {
  type Plan,
  type PlanSetup,
  planForLifts,
  planForSkills,
  planPrescriptionOf,
  planPropose,
} from "../../src/rules/plan-proposal";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
  prescriptionEquals,
} from "../../src/rules/renfo-planner";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { newPartForm, type PartForm } from "../../src/rules/session-form";
import type { Sex } from "../../src/rules/sex";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { planTexts } from "../../src/texts/texts";
import { compare } from "../comparison/compare";
import { movement, movementCatalogue, movements, placeCatalogue, skillCatalogue } from "../comparison/made-up";

const choices = newMovementChoices(movements.values(), movementCatalogue);

const PRESCRIPTIONS = [PRESCRIPTION_BASE, PRESCRIPTION_STRENGTH, PRESCRIPTION_POWER];

interface Athlete {
  skills: string[];
  asked: Record<string, string>;
  lifts: string[];
  area: string | null;
  warmups: boolean;
  levels: Record<string, number>;
  records: RepMaxRecord[];
  history: Session[];
  barKg: number;
  sex: Sex | null;
  partRestSeconds: number;
  drawn: string[];
  extra: string[];
}

function planOf(given: Athlete): Plan {
  const { records, history, barKg, sex, partRestSeconds } = given;
  const setup: PlanSetup = {
    // What the app changed (ADR 0073, 0074 and 0075) is tested in plan-pages.test.ts and load-steps.test.ts.
    data: { catalogue: movementCatalogue, movements, records, history, today: "2026-12-14", asSite: true },
    choices,
    tree: skillCatalogue,
    progress: newSkillProgress(skillCatalogue, given.levels),
    athlete: { ...newAthlete(), barKg, sex, partRestSeconds },
    warmupEnabled: given.warmups,
    text: planTexts,
  };
  const area = placeCatalogueFindArea(placeCatalogue, given.area);
  const ids = given.lifts.map((name) => movement(name).id);
  const plan = ids.length > 0 ? planForLifts(setup, ids, area) : planForSkills(setup, given.skills, given.asked, area);
  if (!plan) throw new Error("The choice is refused");
  return plan;
}

const loadText = (load: PlannedLoad | null) => (load ? `${load.value} ${load.unit}${load.pair ? " x 2" : ""}` : "-");

/** « half »: the site misreads such a load, see « a load with half a kilo » in plan-pages.test.ts. */
const kgText = (kg: Decimal | null) =>
  kg === null ? "-" : kg.remainder(Decimal.of(1)).equals(Decimal.of(0)) ? kg.toString() : "half";

const short = (p: Prescription) =>
  prescriptionEquals(p, PRESCRIPTION_STRENGTH) ? "S" : prescriptionEquals(p, PRESCRIPTION_POWER) ? "P" : "B";

/** Every movement that a draw may give for a line, by drawing each. */
function draws(plan: Plan, parts: readonly PartForm[], index: number, line: number, drawn: readonly string[]) {
  const nameOf = (part: PartForm) => choices.all.find((m) => m.id === part.movements[line])?.name;
  let count = 1;
  const names: (string | undefined)[] = [];
  let restarted = false;
  for (let i = 0; i < count; i++) {
    const found = planDraw(plan, parts, index, line, drawn, (of) => {
      count = of;
      return i;
    });
    if (!found) return null;
    names.push(nameOf(found.part));
    restarted = drawn.length > 0 && found.drawn.length === 1;
  }
  const part = parts[index];
  return { current: part && nameOf(part), names, restarted };
}

compare("plans", (given: Athlete) => {
  const plan = planOf(given);
  const { data } = plan;
  const all = [...movements.values()];
  const seedOf = (m: Movement) => movementCatalogueFind(movementCatalogue, m.nameKey);
  const used = all.flatMap((m) => {
    const seed = seedOf(m);
    return seed && (seed.isLift || seed.implements) ? [{ m, seed }] : [];
  });

  const extra = newPartForm({
    type: "accessory",
    movements: [...given.extra, "Rest"].map((name) => movement(name).id),
  });
  const parts = [...planPropose(plan).parts, extra];
  const [first] = plan.skills;
  const warmup = parts.find((p) => p.warmup);
  return {
    types: plan.types,
    proposedTypes: plan.proposedTypes,
    maxes: plan.maxes,
    loads: used
      .map(
        ({ m }) =>
          `${PRESCRIPTIONS.map((p) => loadText(planLoad(data, m, p))).join(" / ")}; ${loadText(planHold(data, m))}`,
      )
      .join(" | "),
    barbells: used.flatMap(({ seed }) => PRESCRIPTIONS.map((p) => kgText(planBarbellKg(data, seed, p)))).join(" "),
    holds: all.flatMap((m) => planHoldOf(data, m, Decimal.of(given.barKg), planTexts) ?? []),
    lifts: plan.lifts.map((l) => ({ lift: l.lift.id, seed: l.seed.name, max: l.max, attempt: l.attempt })),
    prescriptions: all.map((m) => short(planPrescriptionOf(plan, m.name))).join(""),
    replacing: first
      ? all.map((m) => short(planPrescriptionOf(plan, m.name, first.supportedBy[0]?.movement))).join("")
      : null,
    says: parts
      .filter((p) => p !== extra && p.type === "accessory" && !p.warmup)
      .map((p) => p.description?.replace(/^Superset . · /, "")),
    warmup: warmup
      ? {
          description: warmup.description,
          movements: warmup.movements,
          reps: warmup.reps,
          qty: warmup.qty.map(({ line, unit, value }) => ({ line, unit, value })),
          moreSets: warmup.moreSets,
        }
      : null,
    draws: parts.flatMap((part, index) =>
      part === extra || part.type !== "accessory" || part.warmup
        ? []
        : part.movements.slice(0, -1).map((_, line) => {
            const found = draws(plan, parts, index, line, given.drawn);
            if ((found !== null) !== planCanDraw(plan, parts, index, line)) throw new Error("planCanDraw differs");
            return found;
          }),
    ),
  };
});
