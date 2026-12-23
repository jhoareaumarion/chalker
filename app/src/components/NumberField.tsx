import { Field, type FieldProps } from "./Field";
import { NumberInput } from "./NumberInput";

export interface NumberFieldProps extends FieldProps {
  /** As it is typed: « 97,5 ». The screen checks it. */
  value: string;
  onChange: (value: string) => void;
  unit?: string;
  /** Opens the keyboard that has a comma. */
  decimal?: boolean;
  /** Its width in characters. */
  width?: 4 | 6;
  maxLength?: number;
}

/** A number to type, with its unit. */
export function NumberField({ value, onChange, unit, decimal, width = 6, maxLength, ...field }: NumberFieldProps) {
  return (
    <Field {...field}>
      {(control) => {
        const input = (
          <NumberInput
            {...control}
            value={value}
            onChange={onChange}
            decimal={decimal}
            width={width}
            maxLength={maxLength}
          />
        );
        return unit ? (
          <div className="with-unit">
            {input}
            <span className="unit">{unit}</span>
          </div>
        ) : (
          input
        );
      }}
    </Field>
  );
}
