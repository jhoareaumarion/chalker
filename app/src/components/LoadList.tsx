import { componentTexts } from "../texts/texts";
import { Button } from "./Button";
import { ErrorMessage } from "./ErrorMessage";
import { NumberInput } from "./NumberInput";
import { Tag } from "./Tag";

export interface LoadListProps {
  /** The id of what names the list. */
  labelledBy: string;
  /** One load a set, as it is typed; blank when it is not noted. */
  loads: readonly string[];
  /** The set that has the max: it says so, and has no buttons. Null when there is no max. */
  top: number | null;
  /** What the buttons of a set add, in kg. */
  steps: readonly number[];
  /** Whether a set has a load to add to, its own or one above it. */
  canAdd: (set: number) => boolean;
  onAdd: (set: number, kg: number) => void;
  onChange: (set: number, load: string) => void;
  /** The field of a set was left. */
  onLeave: (set: number) => void;
  /** The load that was refused, and why. */
  error?: { set: number; text: string } | undefined;
}

const french = (kg: number) => String(kg).replace(".", ",");

/** The load of each set of a lift, any of which may be left blank, with buttons for the next load on the bar. */
export function LoadList(props: LoadListProps) {
  const { labelledBy, loads, top, steps, canAdd, onAdd, onChange, onLeave, error } = props;
  const errorId = `${labelledBy}-error`;
  return (
    <>
      <ol className="list" aria-labelledby={labelledBy}>
        {loads.map((load, at) => {
          const set = String(at + 1);
          const isWrong = error?.set === at;
          return (
            // biome-ignore lint/suspicious/noArrayIndexKey: a set is its place in the list.
            <li key={at} className="set-edit">
              <span className="set-edit-i num" aria-hidden="true">
                {set}
              </span>
              <NumberInput
                className="set-edit-n"
                aria-label={componentTexts("Loads.Of", set)}
                aria-describedby={isWrong ? errorId : undefined}
                aria-invalid={isWrong ? true : undefined}
                placeholder={componentTexts("Loads.Dash")}
                decimal
                maxLength={6}
                value={load}
                onChange={(typed) => onChange(at, typed)}
                // One tap selects it: typing replaces it, which undoes a tap too many on a button.
                onFocus={(event) => event.currentTarget.select()}
                onBlur={() => onLeave(at)}
              />
              {at === top ? (
                <Tag>{componentTexts("Loads.Max")}</Tag>
              ) : (
                <div className="load-steps">
                  {steps.map((kg) => (
                    <Button
                      key={kg}
                      small
                      disabled={!canAdd(at)}
                      name={componentTexts("Loads.More", set, french(kg))}
                      onClick={() => onAdd(at, kg)}
                    >
                      {`+${french(kg)}`}
                    </Button>
                  ))}
                </div>
              )}
            </li>
          );
        })}
      </ol>
      {error && <ErrorMessage id={errorId}>{error.text}</ErrorMessage>}
    </>
  );
}
