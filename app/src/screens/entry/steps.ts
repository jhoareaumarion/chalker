import type { ComponentType } from "react";
import type { PartType } from "../../rules/session";
import type { StepsStep } from "../../rules/steps-flow";
import { EndStep } from "./steps/EndStep";
import { FiguresStep } from "./steps/FiguresStep";
import { LiftStep } from "./steps/LiftStep";
import { LinesStep } from "./steps/LinesStep";
import { MovesStep } from "./steps/MovesStep";
import { PartStep } from "./steps/PartStep";
import { PartsStep } from "./steps/PartsStep";
import { RestStep } from "./steps/RestStep";
import { RpeStep } from "./steps/RpeStep";
import { SeriesStep } from "./steps/SeriesStep";
import { SetsStep } from "./steps/SetsStep";
import { SummaryStep } from "./steps/SummaryStep";
import { TextStep } from "./steps/TextStep";
import { TimeStep } from "./steps/TimeStep";
import { TypeStep } from "./steps/TypeStep";

/** The page of each step. */
export const steps: Readonly<Record<StepsStep, ComponentType>> = {
  type: TypeStep,
  part: PartStep,
  time: TimeStep,
  rest: RestStep,
  text: TextStep,
  buyIn: LinesStep,
  round: LinesStep,
  moves: MovesStep,
  figures: FiguresStep,
  sets: SetsStep,
  lift: LiftStep,
  series: SeriesStep,
  parts: PartsStep,
  end: EndStep,
  rpe: RpeStep,
  summary: SummaryStep,
};

/** The types that can be chosen, in order. */
export const offeredTypes: readonly PartType[] = [
  "amrap",
  "emom",
  "for_time",
  "strength",
  "accessory",
  "rest",
  "free_form",
];
