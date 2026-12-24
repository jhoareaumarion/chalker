import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { useData } from "../../data/useData";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import { PR_CHOICE_OF } from "./addresses";
import { pickerTexts as texts } from "./liftWords";
import { PrPicker } from "./PrPicker";
import { readPrChoices } from "./readers";

/** The picker of a PR session with a lift already ticked: « Prévoir » and « Retester ». */
function PrChoiceOf({ lift, reps }: { lift: string; reps: string }) {
  const families = useData(readPrChoices, useToday());
  return families ? (
    <PrPicker families={families} asked={{ movementId: lift, reps: Number(reps) }} open={open} />
  ) : (
    <BackTitle href={BACK} title={texts("Session.Lifts.Title")} />
  );
}

export default page(PR_CHOICE_OF, PrChoiceOf);
