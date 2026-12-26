import { type ReactNode, useId, useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { LiftPictogram } from "../../components/LiftPictogram";
import { Pick } from "../../components/Pick";
import { Picks } from "../../components/Picks";
import { SearchField } from "../../components/SearchField";
import { BACK } from "../../navigation";
import { areaOfClass } from "../../rules/bookings";
import type { Interference } from "../../rules/lift-interference";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { usePreparing } from "../bookings/preparing";
import { NoDrop } from "../NoDrop";
import { interferenceOf, interferenceReason, pickerTexts as texts } from "./liftWords";

export interface PickerTile {
  readonly id: string;
  readonly name: string;
  /** The words the search finds it by. */
  readonly keywords: string;
  readonly note: ReactNode;
  readonly mark?: { short: string; name: string } | undefined;
  readonly interferences: readonly { readonly movementId: string; readonly interference: Interference }[];
}

export interface PickerFamily<Tile> {
  readonly family: string;
  readonly tiles: readonly Tile[];
}

export interface LiftPickerProps<Tile extends PickerTile> {
  eyebrow: string;
  title: string;
  hint: string;
  /** Said when nothing, or too much, is chosen. */
  refused: string;
  /** How many lifts at most. */
  most: number;
  families: readonly PickerFamily<Tile>[];
  /** The ids ticked when it opens. */
  initial: readonly string[];
  /** Above the lifts: what their signs mean. */
  legend?: ReactNode;
  /** « Ta séance ». */
  chosenTitle: string;
  /** What the card of a chosen lift holds, above its warning. */
  card: (tile: Tile) => ReactNode;
  /** The head of that card, after its name. */
  head?: (tile: Tile) => ReactNode;
  submit: string;
  /** The chosen ids, in the order of the tiles. */
  onSubmit: (ids: readonly string[]) => void;
}

/** What a search compares: without accents or capitals. */
const fold = (text: string) =>
  text
    .normalize("NFD")
    .replace(/\p{Mn}/gu, "")
    .toLowerCase();

/** The family of a lift is its key, capitalised: the names stay in English. */
const titled = (family: string) => family.charAt(0).toUpperCase() + family.slice(1);

/** The first step of a session built around lifts: 1 to a few of them, each saying which of the others it hinders. */
export function LiftPicker<Tile extends PickerTile>(props: LiftPickerProps<Tile>) {
  const { families, most, initial } = props;
  const id = useId();
  const [ticked, setTicked] = useState<readonly string[]>(initial);
  const [searched, setSearched] = useState("");
  const [refused, setRefused] = useState(false);
  const tiles = families.flatMap((f) => f.tiles);
  const chosen = tiles.filter((tile) => ticked.includes(tile.id));
  const words = fold(searched).split(/\s+/).filter(Boolean);
  const isShown = (tile: Tile) => words.every((word) => fold(tile.keywords).includes(word));
  const found = tiles.filter(isShown).length;
  const status =
    words.length === 0
      ? texts("Session.Search.All", String(tiles.length))
      : found === 0
        ? texts("Session.Search.None")
        : texts(found === 1 ? "Session.Search.One" : "Session.Search.Other", String(found), String(tiles.length));

  /** « Gêne Deadlift », or « Peut gêner tes 2 lifts »: the strongest of what the other chosen lifts cause. */
  const warning = (tile: Tile) => {
    const others = tile.interferences.filter((i) => ticked.includes(i.movementId));
    const strong = others.filter((i) => i.interference.level === "strong");
    const said = strong.length > 0 ? strong : others;
    const [first] = said;
    if (!first) return undefined;
    const other = tiles.find((t) => t.id === first.movementId)?.name ?? "";
    return interferenceOf(
      first.interference,
      said.length === 1 ? other : texts("Session.Warn.Many", String(said.length)),
    );
  };
  /** Why, for each of them: « Gêne Deadlift : c’est le même mouvement, une extension de hanche ». */
  const why = (tile: Tile) =>
    chosen
      .flatMap((other) => {
        const found = tile.interferences.find((i) => i.movementId === other.id);
        return found
          ? [
              texts(
                "Interference.Why",
                interferenceOf(found.interference, other.name),
                interferenceReason(found.interference),
              ),
            ]
          : [];
      })
      .join(". ");

  const booked = usePreparing();
  const submit = () => {
    if (chosen.length === 0 || chosen.length > most) {
      setRefused(true);
      return scrollTo(0, 0);
    }
    setRefused(false);
    props.onSubmit(chosen.map((tile) => tile.id));
  };

  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        submit();
      }}
    >
      <ClassEyebrow>{props.eyebrow}</ClassEyebrow>
      <BackTitle href={BACK} title={props.title} />
      <p className="muted">{props.hint}</p>
      {refused && (
        <Alert kind="error" role="alert">
          {props.refused}
        </Alert>
      )}
      {props.legend}
      <NoDrop area={booked && areaOfClass(booked)} />
      <SearchField
        label={texts("Session.Search")}
        placeholder={texts("Session.Search.Placeholder")}
        value={searched}
        onChange={setSearched}
      />
      <p className="muted small num" role="status">
        {status}
      </p>
      <div className="stack">
        {families.map(({ family, tiles: all }) => {
          const shown = all.filter(isShown);
          return (
            shown.length > 0 && (
              <section key={family} className="stack-sm" aria-labelledby={`${id}-${family}`}>
                <h2 className="lift-group-title" id={`${id}-${family}`}>
                  {titled(family)}
                </h2>
                <Picks look="movements">
                  {shown.map((tile) => {
                    const checked = ticked.includes(tile.id);
                    const warn = warning(tile);
                    return (
                      <Pick
                        key={tile.id}
                        name={tile.name}
                        picture={<LiftPictogram lift={tile.name} />}
                        note={tile.note}
                        mark={tile.mark}
                        {...(warn && { warning: warn })}
                        checked={checked}
                        disabled={!checked && ticked.length >= most}
                        onChange={(on) =>
                          setTicked(on ? [...ticked, tile.id] : ticked.filter((each) => each !== tile.id))
                        }
                      />
                    );
                  })}
                </Picks>
              </section>
            )
          );
        })}
      </div>
      <section className="stack-sm" aria-labelledby={`${id}-chosen`}>
        <h2 id={`${id}-chosen`}>
          {props.chosenTitle}{" "}
          <span className="muted small num">{texts("Session.Count", String(chosen.length), String(most))}</span>
        </h2>
        <ul className="stack-sm">
          {chosen.map((tile) => (
            <li key={tile.id} className="card stack-sm">
              <div className="lift-head">
                <LiftPictogram lift={tile.name} />
                <h3 className="item-title">{tile.name}</h3>
                {props.head?.(tile)}
              </div>
              {props.card(tile)}
              {why(tile) && (
                <p>
                  <span className="pick-warn">
                    <Icon name="i-warn" />
                    <span>{why(tile)}</span>
                  </span>
                </p>
              )}
            </li>
          ))}
        </ul>
      </section>
      <ActionBar>
        <Button type="submit" look="primary">
          {props.submit}
        </Button>
      </ActionBar>
    </form>
  );
}
