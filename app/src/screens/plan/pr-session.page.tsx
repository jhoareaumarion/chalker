import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { useData } from "../../data/useData";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import { PR_CHOICE } from "./addresses";
import { pickerTexts as texts } from "./liftWords";
import { PrPicker } from "./PrPicker";
import { readPrChoices } from "./readers";

function PrChoice() {
  const families = useData(readPrChoices, useToday());
  return families ? (
    <PrPicker families={families} open={open} />
  ) : (
    <BackTitle href={BACK} title={texts("Session.Lifts.Title")} />
  );
}

export default page(PR_CHOICE, PrChoice);
