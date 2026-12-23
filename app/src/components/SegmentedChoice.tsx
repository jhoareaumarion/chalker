import type { FieldProps } from "./Field";
import { FieldGroup } from "./FieldGroup";
import { Segments, type SegmentsProps } from "./Segments";

/** A question with a few short answers, all on screen. */
export function SegmentedChoice<Value extends string>(props: FieldProps & Omit<SegmentsProps<Value>, "name">) {
  const { options, value, onChange, look, ...field } = props;
  return (
    <FieldGroup {...field}>
      <Segments options={options} value={value} onChange={onChange} {...(look && { look })} />
    </FieldGroup>
  );
}
