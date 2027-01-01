// The texts of the site that a proposed Renfo is written with: those of its parts, which are saved with them, and what the
// load of a hold comes from.

/** What a movement of a practice is done with, by the instruction of its regression in the seed. */
export type PlanRegression =
  | "lower-box"
  | "higher-box"
  | "hands-raised"
  | "step-feet"
  | "then-step-over"
  | "higher-jump"
  | "seated-on-box"
  | "to-parallel"
  | "tucked"
  | "more-upright";

/** The keys of the site, and some of the app only: "Plan.Part.Reps.Best" (ADR 0073), "….Far", "….Own" and "Plan.Why.*" (0075, 0076). */
export type PlanTextKey =
  | "Plan.Part.Warmup"
  | "Plan.Part.Superset"
  | "Plan.Part.Reps"
  | "Plan.Part.Reps.Best"
  | "Plan.Part.Reps.Far"
  | "Plan.Part.Reps.Own"
  | `Plan.Why.${"Reps" | "Reps.One" | "Up" | "Down" | "Reserve.0" | "Reserve.1" | "Wait" | "Wait.One" | "Top" | "Short" | "Missed" | "Several"}`
  | "Plan.Part.Target"
  | "Plan.Part.Type.Base"
  | "Plan.Part.Type.Strength"
  | "Plan.Part.Type.Power"
  | "Plan.Part.Power"
  | "Plan.Part.Hold"
  | "Plan.Part.Type.Transfer"
  | "Plan.Part.Practice.Half"
  | "Plan.Part.Practice.HalfSeconds"
  | "Plan.Part.Practice.Negative"
  | "Plan.Part.Practice.ShortHold"
  | "Plan.Part.Practice.Reps"
  | "Plan.Part.Practice.Easier"
  | "Plan.Part.Practice.Instruction"
  | "Plan.Hold.Max"
  | "Plan.Hold.Max.Estimated"
  | "Plan.Hold.Share"
  | "Plan.Hold.EachHand"
  | "Plan.Hold.Lifted"
  | "Plan.Hold.Estimated"
  | "Plan.Hold.None"
  | "Plan.Hold.None.Bar"
  | `Plan.Regression.${PlanRegression}`;

/** Reads a text and fills its slots: `planTexts` of src/texts. */
export type PlanText = (key: PlanTextKey, ...slots: string[]) => string;
