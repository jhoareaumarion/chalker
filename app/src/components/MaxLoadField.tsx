import { useId } from "react";
import { componentTexts } from "../texts/texts";
import { Field, type FieldProps } from "./Field";
import { NumberInput } from "./NumberInput";

export interface MaxLoadFieldProps extends FieldProps {
  /** As it is typed: « 97,5 ». The screen checks it. */
  value: string;
  onChange: (value: string) => void;
  /** The set that has it, from 0, among `sets`. */
  place: number;
  sets: number;
  onPlace: (set: number) => void;
}

/** The heaviest load of some sets, and the set that has it: « 140 kg à la série 8 ». */
export function MaxLoadField({ value, onChange, place, sets, onPlace, ...field }: MaxLoadFieldProps) {
  const placeId = useId();
  return (
    <Field {...field}>
      {(control) => (
        <div className="with-unit max-place">
          <NumberInput
            {...control}
            value={value}
            onChange={onChange}
            onFocus={(event) => event.currentTarget.select()}
            decimal
            width={6}
            maxLength={6}
          />
          <span className="unit">{componentTexts("Chart.Kg")}</span>
          <label className="unit" htmlFor={placeId}>
            {componentTexts("Loads.Max.At")}
          </label>
          <select
            id={placeId}
            className="input input-num set-edit-n"
            value={String(place)}
            onChange={(event) => onPlace(Number(event.target.value))}
          >
            {Array.from({ length: sets }, (_, at) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: a set is its place in the list.
              <option key={at} value={String(at)}>
                {at + 1}
              </option>
            ))}
          </select>
        </div>
      )}
    </Field>
  );
}
