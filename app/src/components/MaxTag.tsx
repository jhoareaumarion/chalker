import { componentTexts } from "../texts/texts";
import { classes } from "./classes";
import { Icon } from "./Icon";

/**
 * A load with where it comes from: "pr" the athlete's record, "estimate" computed from another one, "start" a base to
 * begin with. The sign is read by a screen reader as a word.
 */
export function MaxTag({ from, load }: { from: "pr" | "estimate" | "start"; load: string }) {
  return (
    <span className={classes("tag", from !== "estimate" && `tag-${from}`)}>
      {from === "estimate" ? (
        <span aria-hidden="true">{"≈"}</span>
      ) : (
        <Icon name={from === "pr" ? "i-star" : "i-sprout"} small />
      )}
      <span className="visually-hidden">{componentTexts(`Max.${from}`)} </span>
      {load}
    </span>
  );
}
