import type { ReactNode } from "react";
import { CardLink } from "../../../components/CardLink";
import { MovementTile } from "../../../components/MovementTile";
import { TileRow } from "../../../components/TileRow";
import type { StepsPart } from "../../../rules/session-steps";
import { stepsTilesOf, stepsTitleOf, stepsTypeName } from "../../../rules/steps-text";
import { StepLink } from "../StepLink";
import { words } from "../source";

export interface PartEntryProps {
  part: StepsPart;
  /** At the end of the title: the score, or a menu. */
  end?: ReactNode;
  onOpen: () => void;
  /** After the title: « modifié ». */
  tag?: ReactNode;
  /** Between the title and the movements: what an attempt changes of its benchmark. */
  changes?: ReactNode;
  /** Why the movements of a proposed part have their reps and their load, a line each. */
  whys?: readonly { readonly name: string | null; readonly text: string }[];
  /** A proposed lift: its own title, and its card in place of the movements. */
  card?: { readonly title: string; readonly content: ReactNode } | undefined;
}

/** A part that was entered, on a card that opens its first page. */
export function PartEntry({ part, end, onOpen, tag, changes, whys = [], card }: PartEntryProps) {
  return (
    <CardLink gap="sm">
      <div className="session-head">
        <h2 className="part-label">
          <StepLink
            className="stretched part-kind"
            onOpen={() => {
              onOpen();
            }}
          >
            {card?.title ?? stepsTitleOf(part, words)}
          </StepLink>
          {tag && <> {tag}</>}
        </h2>
        {end}
      </div>
      {changes}
      {card?.content ?? <Content part={part} />}
      {whys.map(({ name, text }) => (
        <p key={name} className="muted small">
          {name !== null && <strong>{name} </strong>}
          {text}
        </p>
      ))}
    </CardLink>
  );
}

function Content({ part }: { part: StepsPart }) {
  // A rest has no movement to show; a text is shown as it was written.
  if (part.type === "rest") return null;
  if (part.type === "free_form") {
    const lines = part.text.split("\n").filter((line) => line.trim() !== "");
    return (
      <ul className="movement-lines">
        {lines.map((line, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
          <li key={at}>{line.trim()}</li>
        ))}
      </ul>
    );
  }
  return (
    <div className="part-tiles">
      <TileRow>
        {stepsTilesOf(part, words).map(({ movement, rest, scheme }, at) => (
          <MovementTile
            // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
            key={at}
            movement={movement}
            {...(rest && { name: stepsTypeName("rest", words) })}
            scheme={scheme.split("\n").flatMap((row, i) => (i > 0 ? [<br key={row} />, row] : [row]))}
          />
        ))}
      </TileRow>
    </div>
  );
}
