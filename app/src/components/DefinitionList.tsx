import { Fragment, type ReactNode } from "react";

export interface Definition {
  term: string;
  value: ReactNode;
  /** The value is a number: its digits line up. */
  num?: boolean;
}

/** Terms and their values, in two columns. */
export function DefinitionList({ items }: { items: readonly Definition[] }) {
  return (
    <dl className="dl">
      {items.map(({ term, value, num }) => (
        <Fragment key={term}>
          <dt>{term}</dt>
          <dd className={num ? "num" : undefined}>{value}</dd>
        </Fragment>
      ))}
    </dl>
  );
}
