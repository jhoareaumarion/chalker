import { useEffect, useId, useRef, useState } from "react";
import { componentTexts } from "../texts/texts";
import { Button } from "./Button";
import { ErrorMessage } from "./ErrorMessage";
import { IconButton } from "./IconButton";
import { NumberInput } from "./NumberInput";

export interface SetColumn {
  unit: "reps" | "s" | "kg" | "cm" | "m" | "cal";
  /** The standard loads, « 17,5 »: the value is then picked, not typed. */
  choices?: readonly string[];
}

export interface EditedSet {
  /** One value per column, as it is typed; empty when it is not given. */
  values: readonly string[];
  warmup?: boolean;
}

/** `Set` is a set with what the screen keeps beside its values; a set just added has none of it. */
export interface SetListProps<Set extends EditedSet> {
  columns: readonly SetColumn[];
  sets: readonly Set[];
  onChange: (sets: (Set | EditedSet)[]) => void;
  /** Each set can be marked as a warm-up. */
  warmup?: boolean;
  /** How many sets at most. */
  most: number;
  /** The value that was refused, and why. */
  error?: { set: number; column: number; text: string };
}

/** The sets of a movement, one row each: added from the one before, removed, or all made as the last one touched. */
export function SetList<Set extends EditedSet>(props: SetListProps<Set>) {
  const { columns, sets, onChange, warmup, most, error } = props;
  const id = useId();
  const list = useRef<HTMLOListElement>(null);
  const [touched, setTouched] = useState(0);
  // Where the focus goes once the rows are drawn again.
  const focus = useRef<{ set: number; on: "value" | "remove" }>(undefined);
  useEffect(() => {
    if (!focus.current) return;
    const { set, on } = focus.current;
    focus.current = undefined;
    list.current?.children[set]?.querySelector<HTMLElement>(on === "value" ? "input, select" : "button")?.focus();
  });

  const last = Math.min(touched, sets.length - 1);
  const differ = columns.some((_, column) => sets.some(({ values }) => values[column] !== sets[0]?.values[column]));

  const change = (at: number, changed: Set) => onChange(sets.map((set, other) => (other === at ? changed : set)));
  const remove = (at: number) => {
    if (at < last) setTouched(last - 1);
    focus.current = { set: Math.min(at, sets.length - 2), on: "remove" };
    onChange(sets.filter((_, other) => other !== at));
  };

  return (
    <div className="stack-sm">
      <ol className="list" ref={list}>
        {sets.map((set, at) => {
          const number = String(at + 1);
          return (
            // biome-ignore lint/suspicious/noArrayIndexKey: a set is its place in the list.
            <li key={at} className="set-edit">
              <span className="set-edit-i num" aria-hidden="true">
                {number}
              </span>
              {columns.map((column, place) => {
                const refused = error?.set === at && error.column === place;
                return (
                  <SetValue
                    key={column.unit}
                    column={column}
                    set={number}
                    value={set.values[place] ?? ""}
                    error={refused ? `${id}-error` : undefined}
                    onFocus={() => setTouched(at)}
                    onChange={(value) => {
                      setTouched(at);
                      change(at, { ...set, values: set.values.map((old, other) => (other === place ? value : old)) });
                    }}
                  />
                );
              })}
              <IconButton
                icon="i-trash"
                look="ghost-danger"
                name={componentTexts("Set.Remove", number)}
                title={componentTexts("Set.Remove", number)}
                disabled={sets.length === 1}
                onClick={() => remove(at)}
              />
              {warmup && (
                <label className="check set-edit-warm">
                  <input
                    type="checkbox"
                    checked={set.warmup ?? false}
                    onChange={(event) => change(at, { ...set, warmup: event.target.checked })}
                    aria-label={componentTexts("Set.Warmup.Name", number)}
                  />{" "}
                  {componentTexts("Set.Warmup")}
                </label>
              )}
            </li>
          );
        })}
      </ol>
      {error && <ErrorMessage id={`${id}-error`}>{error.text}</ErrorMessage>}
      <Button
        block
        icon="i-plus"
        disabled={sets.length >= most}
        onClick={() => {
          focus.current = { set: sets.length, on: "value" };
          setTouched(sets.length);
          onChange([...sets, { values: sets.at(-1)?.values ?? columns.map(() => "") }]);
        }}
      >
        {componentTexts("Set.Add")}
      </Button>
      {differ && (
        <Button
          block
          icon="i-copy"
          onClick={() => {
            const values = sets[last]?.values ?? [];
            focus.current = { set: last, on: "value" };
            onChange(sets.map((set) => ({ ...set, values })));
          }}
        >
          {componentTexts("Set.Copy", String(last + 1))}
        </Button>
      )}
    </div>
  );
}

interface SetValueProps {
  column: SetColumn;
  set: string;
  value: string;
  /** The id of the message, when this value was refused. */
  error: string | undefined;
  onFocus: () => void;
  onChange: (value: string) => void;
}

function SetValue({ column: { unit, choices }, set, value, error, onFocus, onChange }: SetValueProps) {
  // The one saved out of the standard loads stays a choice.
  const [saved] = useState(value);
  const what = unit === "kg" ? componentTexts("Set.Load") : unit === "cm" ? componentTexts("Set.Height") : unit;
  const control = {
    "aria-label": componentTexts("Set.Cell", set, what),
    "aria-describedby": error,
    "aria-invalid": error ? (true as const) : undefined,
    onFocus,
  };
  const number = (text: string) => Number(text.replace(",", "."));
  return (
    <>
      {choices ? (
        <select
          {...control}
          className="input input-num set-edit-n"
          value={value}
          onChange={(event) => onChange(event.target.value)}
        >
          {[...new Set(["", ...choices, saved, value])]
            .sort((one, other) => number(one) - number(other))
            .map((choice) => (
              <option key={choice} value={choice}>
                {choice || "–"}
              </option>
            ))}
        </select>
      ) : (
        <NumberInput
          {...control}
          className="set-edit-n"
          value={value}
          onChange={onChange}
          decimal={unit !== "reps"}
          maxLength={8}
        />
      )}
      <span className="unit">{unit}</span>
    </>
  );
}
