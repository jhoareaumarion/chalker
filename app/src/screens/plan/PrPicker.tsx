import { useId, useState } from "react";
import { Segments } from "../../components/Segments";
import { PR_SESSION_MAX_LIFTS, type PrSessionTile, prSessionRepsChosen } from "../../rules/pr-session";
import { type LiftPicked, prProposalAddress } from "./addresses";
import { LiftPicker, type PickerFamily, type PickerTile } from "./LiftPicker";
import { pickerTexts as texts } from "./liftWords";
import { beatText, noteText } from "./readers";

export interface PrPickerProps {
  families: readonly PickerFamily<PrSessionTile>[];
  /** The lift and the rep count that led here. */
  asked?: LiftPicked;
  open: (address: string) => void;
}

interface Tile extends PickerTile {
  readonly of: PrSessionTile;
}

/** Prs/Session.cshtml: the lifts of a PR session, with the rep count to attempt on each. */
export function PrPicker({ families, asked, open }: PrPickerProps) {
  const [reps, setReps] = useState<Readonly<Record<string, number>>>({});
  const repsOf = (tile: PrSessionTile) => {
    const { id } = tile.movement;
    return prSessionRepsChosen(
      tile.seed,
      reps[id] ?? (asked?.movementId === id ? asked.reps : null),
      tile.retests.map((r) => r.reps),
    );
  };
  const tiles = families.map(({ family, tiles }) => ({
    family,
    tiles: tiles.map((of): Tile => {
      const [retest] = of.retests;
      return {
        of,
        id: of.movement.id,
        name: of.movement.name,
        keywords: keywordsOf(of),
        note: noteText(of.note),
        mark: retest && {
          short: texts("Session.Retest.Mark", of.retests.map((r) => `${r.reps}RM`).join(", "), String(retest.months)),
          name: texts("Session.Retest.Name", of.retests.map((r) => `${r.reps}RM`).join(", "), String(retest.months)),
        },
        interferences: of.interferences,
      };
    }),
  }));
  const known = tiles.some((f) => f.tiles.some((t) => t.id === asked?.movementId));
  return (
    <LiftPicker
      eyebrow={texts("Session.Step")}
      title={texts("Session.Lifts.Title")}
      hint={texts("Session.Lifts.Hint", String(PR_SESSION_MAX_LIFTS))}
      refused={texts("Session.Error", String(PR_SESSION_MAX_LIFTS))}
      most={PR_SESSION_MAX_LIFTS}
      families={tiles}
      initial={known && asked ? [asked.movementId] : []}
      chosenTitle={texts("Session.Chosen")}
      card={(tile) => (
        <Reps tile={tile.of} value={repsOf(tile.of)} onChange={(n) => setReps({ ...reps, [tile.id]: n })} />
      )}
      submit={texts("Session.Submit")}
      onSubmit={(ids) => {
        const all = families.flatMap((f) => f.tiles);
        open(
          prProposalAddress(
            ids.flatMap((id) => {
              const tile = all.find((t) => t.movement.id === id);
              return tile ? [{ movementId: id, reps: repsOf(tile) }] : [];
            }),
          ),
        );
      }}
    />
  );
}

const keywordsOf = ({ seed }: PrSessionTile) =>
  `${seed.name} ${seed.family ?? ""} ${
    seed.pattern ? texts(`Session.Keywords.${seed.pattern}` as "Session.Keywords.squat") : ""
  }`;

function Reps({ tile, value, onChange }: { tile: PrSessionTile; value: number; onChange: (reps: number) => void }) {
  const id = useId();
  const current = tile.options.find((o) => o.reps === value) ?? tile.options[0];
  const [first] = tile.retests;
  return (
    <>
      <fieldset className="field" aria-labelledby={id}>
        <legend className="visually-hidden" id={id}>
          {texts("Session.Reps.Legend", tile.movement.name)}
        </legend>
        <Segments
          options={tile.options.map((o) => ({ value: String(o.reps), text: `${o.reps}RM` }))}
          value={String(value)}
          onChange={(chosen) => onChange(Number(chosen))}
        />
      </fieldset>
      {tile.options.length === 1 && <p className="hint">{texts("Session.Reps.DropOnly")}</p>}
      {current && <p className="lift-max">{beatText(current.beat, current.reps)}</p>}
      {first && (
        <p className="hint">
          {tile.retests.length === 1
            ? texts("Session.Retest.HintOne", String(first.reps), String(first.months))
            : texts(
                "Session.Retest.HintMany",
                tile.retests.map((r) => texts("Session.Retest.Rep", String(r.reps), String(r.months))).join(", "),
              )}
        </p>
      )}
    </>
  );
}
