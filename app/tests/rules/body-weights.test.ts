import {
  type BodyWeight,
  type BodyWeightInputValid,
  bodyWeightCorrect,
  bodyWeightDeleted,
  bodyWeightFatPercent,
  bodyWeightForget,
  bodyWeightReceive,
  bodyWeightReceived,
  bodyWeightTyped,
  bodyWeightUpdate,
  type LocalNow,
  type ReceivedWeighIn,
} from "../../src/rules/body-weight";
import { compare } from "../comparison/compare";

interface Typed {
  typed: BodyWeightInputValid;
  now: string;
  corrected: BodyWeightInputValid;
  later: string;
}

interface Received {
  weighIn: ReceivedWeighIn;
  now: string;
  again: ReceivedWeighIn;
  later: string;
}

/** `MadeUp.Id("Weight")`. */
const named = "8fdf4408-9eee-daea-a344-bc7e1a7ae769";

// The instants of these cases have the offset of the athlete: their clock is what is written.
const local = (at: string): LocalNow => ({ instant: new Date(at), day: at.slice(0, 10), time: at.slice(11, 19) });

compare("body-weights", (input: Typed | Received) => ("typed" in input ? typed(input) : received(input)));

function typed({ typed, now, corrected, later }: Typed) {
  const weight = bodyWeightTyped(typed, local(now), () => "new");
  return {
    typed: weight,
    corrected: bodyWeightCorrect({ ...weight, id: named }, corrected, local(later)),
    received: bodyWeightReceived(weight),
    deleted: bodyWeightDeleted(weight),
    fatPercent: bodyWeightFatPercent(weight),
  };
}

function received({ weighIn, now, again, later }: Received) {
  const made: BodyWeight = bodyWeightReceive(weighIn, new Date(now), () => named);
  const updated = bodyWeightUpdate(made, again, new Date(later));
  const forgotten = bodyWeightForget(made, new Date(later));
  return {
    made,
    updated,
    forgotten,
    comesBack: bodyWeightUpdate(forgotten, again, new Date(later)) !== null,
    received: bodyWeightReceived(updated ?? made),
    deleted: [bodyWeightDeleted(updated ?? made), bodyWeightDeleted(forgotten)],
    fatPercent: [bodyWeightFatPercent(made), bodyWeightFatPercent(forgotten)],
  };
}
