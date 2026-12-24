import { FigurePictogram } from "../../../components/FigurePictogram";
import { PickLink } from "../../../components/PickLink";
import { Picks } from "../../../components/Picks";
import type { PartType } from "../../../rules/session";
import { stepsAfterType, stepsWithType } from "../../../rules/steps-flow";
import { stepsTypeName } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { useStep } from "../step";
import { offeredTypes } from "../steps";

const notes = {
  amrap: ["Burpee", "Steps.Type.Amrap.Note"],
  emom: ["Bench press", "Steps.Type.Emom.Note"],
  for_time: ["Box jump", "Steps.Type.ForTime.Note"],
  strength: ["Back squat", "Steps.Type.Strength.Note"],
  accessory: ["DB Row", "Steps.Type.Accessory.Note"],
  rest: ["Rest", "Steps.Type.Rest.Note"],
  free_form: ["Walking lunge", "Steps.Type.Text.Note"],
} as const;

/** The type of the first part, or of the next one. */
export function TypeStep() {
  const { entry, at, go } = useStep();
  const choose = (type: PartType) => {
    const chosen = stepsWithType(entry, at.part, type);
    go(stepsAfterType(chosen, at.part), chosen);
  };
  return (
    <StepPage title={texts(at.part > 0 ? "Steps.Type.Next" : "Steps.Type.Title")}>
      <Picks look="movements">
        {offeredTypes.map((type) => (
          <PickLink
            key={type}
            name={stepsTypeName(type, words)}
            note={texts(notes[type][1])}
            picture={<FigurePictogram movement={notes[type][0]} />}
            onClick={() => choose(type)}
          />
        ))}
      </Picks>
    </StepPage>
  );
}
