import type { ComponentType } from "react";
import type { PartType } from "../../rules/session";
import type { StepsStep } from "../../rules/steps-flow";
import { EndStep } from "./steps/EndStep";
import { FiguresStep } from "./steps/FiguresStep";
import { LinesStep } from "./steps/LinesStep";
import { MovesStep } from "./steps/MovesStep";
import { PartsStep } from "./steps/PartsStep";
import { RestStep } from "./steps/RestStep";
import { RpeStep } from "./steps/RpeStep";
import { SummaryStep } from "./steps/SummaryStep";
import { TextStep } from "./steps/TextStep";
import { TimeStep } from "./steps/TimeStep";
import { TypeStep } from "./steps/TypeStep";

/** The page of each step. Null: those of a Force part and of a Renfo made of sets are not written yet (#1103). */
export const steps: Readonly<Record<StepsStep, ComponentType | null>> = {
  type: TypeStep,
  time: TimeStep,
  rest: RestStep,
  text: TextStep,
  buyIn: LinesStep,
  round: LinesStep,
  moves: MovesStep,
  figures: FiguresStep,
  sets: null,
  lift: null,
  series: null,
  parts: PartsStep,
  end: EndStep,
  rpe: RpeStep,
  summary: SummaryStep,
};

/** The types that can be chosen, in order. « Force » and « Renfo » come with their pages (#1103). */
export const offeredTypes: readonly PartType[] = ["amrap", "emom", "for_time", "rest", "free_form"];
