import { type ReactNode, useState } from "react";

/** Holds the value of a control, as its screen does. */
export function Held<Value>({
  start,
  children,
}: {
  start: Value;
  children: (value: Value, set: (value: Value) => void) => ReactNode;
}) {
  const [value, set] = useState(start);
  return children(value, set);
}
