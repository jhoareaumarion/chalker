import { Field, type FieldProps } from "./Field";
import { IconButton } from "./IconButton";
import { NumberInput } from "./NumberInput";

export interface StepperProps extends FieldProps {
  /** As it is typed; the buttons read an empty or a wrong one as 0. */
  value: string;
  onChange: (value: string) => void;
  /** The names of the buttons: « Une série de moins », « Une série de plus ». */
  less: string;
  more: string;
  min: number;
  max: number;
  by?: number;
  unit?: string;
}

/** A count between two buttons, which can also be typed. The buttons stay between `min` and `max`. */
export function Stepper({ value, onChange, less, more, min, max, by = 1, unit, ...field }: StepperProps) {
  const step = (change: number) => {
    const now = /^\d+$/.test(value.trim()) ? Number(value) : 0;
    onChange(String(Math.min(max, Math.max(min, now + change))));
  };
  return (
    <Field {...field}>
      {(control) => (
        <div className="stepper">
          <IconButton icon="i-minus" name={less} title={less} onClick={() => step(-by)} />
          <NumberInput {...control} value={value} onChange={onChange} width={4} maxLength={4} />
          <IconButton icon="i-plus" name={more} title={more} onClick={() => step(by)} />
          {unit && <span className="unit">{unit}</span>}
        </div>
      )}
    </Field>
  );
}
