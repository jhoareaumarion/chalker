import { LiftMax } from "../../../components/LiftMax";
import { partFormNumber } from "../../../rules/session-form";
import type { StepsLift } from "../../../rules/session-steps";
import { stepsMaxOf } from "../../../rules/steps-rules";

/** « 1RM 120 kg », or « 1RM ≈ 121 kg » for an estimate; nothing for a lift without one. */
export function LiftMaxOf({ lift }: { lift: StepsLift }) {
  const max = stepsMaxOf(lift);
  return max && <LiftMax max={`${partFormNumber(max)} kg`} estimated={lift.estimated} />;
}
