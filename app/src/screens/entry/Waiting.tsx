import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { LinkButton } from "../../components/LinkButton";
import { BACK } from "../../navigation";
import type { StepsEntry } from "../../rules/steps-flow";
import { stepsTitleOf } from "../../rules/steps-text";
import { classText } from "../bookings/words";
import { texts, words } from "./source";

export interface WaitingProps {
  asked: StepsEntry;
  draft: StepsEntry;
  onTakeUp: () => void;
  onErase: () => void;
}

/** One draft at a time, and none erased without a tap: the one that is there is not the entry that was asked for. */
export function Waiting({ asked, draft, onTakeUp, onErase }: WaitingProps) {
  return (
    <div className="stack">
      <div className="stack-sm">
        <p className="eyebrow">
          {asked.booked ? classText(asked.booked) : texts(asked.renfo ? "New.Eyebrow.Renfo" : "New.Button")}
        </p>
        <BackTitle href={BACK} title={asked.title ?? texts(asked.renfo ? "Choose.Free" : "Steps.Title")} />
      </div>
      <Alert role="status" title={texts("Steps.Waiting.Title")}>
        <p>{texts("Steps.Waiting", draft.parts.map((part) => stepsTitleOf(part, words)).join(" + "))}</p>
        <ButtonRow>
          <Button small onClick={onTakeUp}>
            {texts("Steps.Waiting.TakeUp")}
          </Button>
          <Button small look="danger" onClick={onErase}>
            {texts("Steps.Waiting.Erase")}
          </Button>
        </ButtonRow>
      </Alert>
      <ActionBar>
        <LinkButton block href={BACK}>
          {texts("Back")}
        </LinkButton>
      </ActionBar>
    </div>
  );
}
