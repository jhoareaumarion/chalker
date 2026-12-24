import { Tag } from "../../components/Tag";
import type { PrescriptionDifference } from "../../rules/benchmark-prescription";
import { trainingTexts } from "../../texts/texts";
import { differenceSentences } from "../sessions/words";

/** Under the title of an attempt, what it changes of its benchmark: the `data-changes` of a card. */
export function BenchmarkChanges({
  differences,
  tagged,
}: {
  differences: readonly PrescriptionDifference[];
  /** The card already says « modifié » beside its title. */
  tagged?: boolean;
}) {
  if (differences.length === 0) return null;
  return (
    <p>
      {!tagged && (
        <>
          <Tag look="modified">{trainingTexts("Modified")}</Tag>{" "}
        </>
      )}
      <span className="muted small">{differenceSentences(differences)}</span>
    </p>
  );
}
