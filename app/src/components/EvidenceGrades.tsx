import { Fragment } from "react";

/** The grades of evidence, each with what it means. */
export function EvidenceGrades({ grades }: { grades: readonly { name: string; meaning: string }[] }) {
  return (
    <dl className="ev-grades">
      {grades.map(({ name, meaning }) => (
        <Fragment key={name}>
          <dt>{name}</dt>
          <dd>{meaning}</dd>
        </Fragment>
      ))}
    </dl>
  );
}
