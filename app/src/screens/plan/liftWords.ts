import type { Interference } from "../../rules/lift-interference";
import liftPickerFr from "../../texts/liftPicker.fr.json";
import liftPlanFr from "../../texts/liftPlan.fr.json";
import { reader } from "../../texts/texts";

/** The pickers of a PR session and of a Renfo for a lift, by the keys of Prs.fr.resx. */
export const pickerTexts = reader(liftPickerFr);

/** The cards of the lifts of a proposal, by the keys of Prs.fr.resx and Sessions.fr.resx. */
export const liftTexts = reader(liftPlanFr);

/** « Gêne Back squat » or « Peut gêner Back squat ». */
export const interferenceOf = ({ level }: Interference, other: string) =>
  pickerTexts(level === "strong" ? "Interference.Strong" : "Interference.Moderate", other);

/** The reason as a sentence without its end: « c’est le même mouvement, un squat ». */
export const interferenceReason = ({ reason, container }: Interference) =>
  pickerTexts(`Interference.Reason.${reason}` as "Interference.Reason.leg-drive", container ?? "");
