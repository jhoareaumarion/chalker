import { trainingTexts } from "../texts/texts";

/** After the text of a set: it made a record, or it was failed. */
export function SetTag({ is }: { is: "pr" | "failed" }) {
  return (
    <span className={is === "pr" ? "tag tag-pr" : "tag tag-error"}>
      {trainingTexts(is === "pr" ? "Set.Pr" : "Set.Failed")}
    </span>
  );
}
