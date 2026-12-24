import { memo, useDeferredValue, useMemo, useRef, useState } from "react";
import { Button } from "../../../components/Button";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { FigurePictogram } from "../../../components/FigurePictogram";
import { PickLink } from "../../../components/PickLink";
import { Picks } from "../../../components/Picks";
import { SearchField } from "../../../components/SearchField";
import type { MovementChoice } from "../../../rules/movement-choices";
import { MOVEMENT_NAME_MAX_LENGTH, MOVEMENT_NAME_MIN_LENGTH } from "../../../rules/movement-rules";
import { NEW_MOVEMENT_PREFIX } from "../../../rules/new-session";
import { PART_MOVEMENT_MAX_PER_PART } from "../../../rules/session";
import { type StepsPlace, stepsMovementsAt } from "../../../rules/steps-flow";
import { stepsFinds, stepsNewName } from "../../../rules/steps-moves";
import { stepsInBlocks, stepsLineCount } from "../../../rules/steps-rules";
import { stepsLineSaid } from "../../../rules/steps-text";
import { StepLink } from "../StepLink";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";

/** The choice of a movement: what is already there, then the whole catalogue by group, filtered while typing. */
export function MovesStep() {
  const step = useStep();
  const { at, source, error, fail, go, next } = step;
  const part = usePart();
  const [asked, setAsked] = useState("");
  // The field follows the keys, and the list comes right after.
  const searched = useDeferredValue(asked.trim());
  const found = useMemo(() => {
    const fits = stepsFinds(searched);
    return source.groups.map(({ group, movements }) => ({
      group,
      movements: movements.filter(({ id }) => fits(source.keys.get(id) ?? "")),
    }));
  }, [searched, source]);
  const count = found.reduce((sum, { movements }) => sum + movements.length, 0);
  const lines = stepsMovementsAt(part, at);
  const headings = useRef(new Map<string, HTMLElement>());

  const place = (to: Omit<StepsPlace, "part" | "buyIn" | "block">): StepsPlace => ({
    part: at.part,
    buyIn: at.buyIn,
    block: at.block,
    ...to,
  });
  const add = (movement: string) => {
    if (stepsLineCount(part) >= PART_MOVEMENT_MAX_PER_PART) {
      return fail({ field: "list", message: errorText("movementCountInvalid") });
    }
    go(place({ step: "figures", movement }));
  };
  const create = () => {
    const name = stepsNewName(asked);
    if (name !== null) return add(`${NEW_MOVEMENT_PREFIX}${name}`);
    const [least, most] = [String(MOVEMENT_NAME_MIN_LENGTH), String(MOVEMENT_NAME_MAX_LENGTH)];
    fail({ field: "list", message: texts("Picker.New.Length", least, most) });
  };
  // The tiles are drawn again only when the search changes them.
  const latest = useRef(add);
  latest.current = add;
  const [choose] = useState(() => (id: string) => latest.current(id));

  const chosenTitle =
    part.type === "emom"
      ? "Steps.Emom.Chosen"
      : stepsInBlocks(part)
        ? "Steps.Block.Chosen"
        : at.buyIn
          ? "Steps.Moves.Chosen.BuyIn"
          : "Steps.Moves.Chosen";
  const message = errorOf(step, "list");
  return (
    <StepPage
      title={texts("Steps.Moves.Title")}
      actions={
        lines.length > 0 && (
          <Button look="primary" onClick={() => next()}>
            {texts("Steps.Continue")}
          </Button>
        )
      }
    >
      <SearchField
        label={texts("Picker.Search.Label")}
        placeholder={texts("Steps.Moves.Placeholder")}
        value={asked}
        onChange={(typed) => {
          if (error) fail(null);
          setAsked(typed);
        }}
      />
      {searched === "" && (
        <nav aria-label={texts("Steps.Moves.Groups")}>
          <ul className="chip-row">
            {found.map(({ group }) => (
              <li key={group}>
                <StepLink
                  onOpen={() => {
                    const heading = headings.current.get(group);
                    heading?.scrollIntoView();
                    heading?.focus({ preventScroll: true });
                  }}
                >
                  {texts(`Group.${group}`)}
                </StepLink>
              </li>
            ))}
          </ul>
        </nav>
      )}
      {searched === "" && lines.length > 0 && (
        <section className="stack-sm" aria-labelledby="entry-chosen">
          <h2 className="part-label" id="entry-chosen">
            {texts(chosenTitle)}
          </h2>
          <Picks look="movements">
            {lines.map((line, i) => (
              <PickLink
                // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
                key={i}
                name={line.name}
                note={stepsLineSaid(part, line, words)}
                picture={<FigurePictogram movement={line.name} />}
                onClick={() => go(place({ step: "figures", line: i }))}
              />
            ))}
          </Picks>
        </section>
      )}
      <p className="muted small num" role="status" hidden={searched === ""}>
        {searched === ""
          ? ""
          : count === 0
            ? texts("Steps.Moves.None", searched)
            : count === 1
              ? texts("Steps.Moves.One")
              : texts("Steps.Moves.Other", String(count))}
      </p>
      {searched !== "" && count === 0 && (
        <div className="stack-sm">
          <Button block icon="i-plus" onClick={create}>
            {texts("Steps.Moves.Create", searched)}
          </Button>
          <p className="hint">{texts("Steps.Moves.Create.Hint")}</p>
        </div>
      )}
      {message && (
        <div role="alert">
          <ErrorMessage id="entry-moves-error">{message}</ErrorMessage>
        </div>
      )}
      {found.map(
        ({ group, movements }) =>
          movements.length > 0 && (
            <section key={group} className="stack-sm" aria-labelledby={`entry-group-${group}`}>
              <h2
                className="part-label"
                id={`entry-group-${group}`}
                tabIndex={-1}
                ref={(heading) => {
                  if (heading) headings.current.set(group, heading);
                }}
              >
                {texts(`Group.${group}`)}
              </h2>
              <Picks look="movements">
                {movements.map((movement) => (
                  <MovementPick key={movement.id} movement={movement} onChoose={choose} />
                ))}
              </Picks>
            </section>
          ),
      )}
    </StepPage>
  );
}

const MovementPick = memo(function MovementPick(props: { movement: MovementChoice; onChoose: (id: string) => void }) {
  const { id, name } = props.movement;
  return <PickLink name={name} picture={<FigurePictogram movement={name} />} onClick={() => props.onChoose(id)} />;
});
