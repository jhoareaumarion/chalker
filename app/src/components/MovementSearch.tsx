import { type ReactNode, useEffect, useId, useRef, useState } from "react";
import { movementPickerTexts as texts } from "../texts/texts";
import { Button } from "./Button";
import { ChoiceGroup } from "./ChoiceGroup";
import { IconButton } from "./IconButton";
import { SearchField } from "./SearchField";
import { searchKey } from "./searchKey";
import { TextField } from "./TextField";

export interface Movement {
  id: string;
  name: string;
}

export interface MovementGroup {
  /** « Haltéro ». */
  name: string;
  movements: readonly Movement[];
}

export interface MovementSearchProps {
  groups: readonly MovementGroup[];
  /** The « × » button: the screen takes the picker away, and the focus goes back to what opened it. */
  onClose: () => void;
  /** Adds a movement that is not in the catalogue. */
  onCreate: (name: string) => void;
  /** Why the new name was refused. */
  createError?: string | undefined;
  /** The bounds of the length of a name. */
  nameLength: { min: number; max: number };
}

interface Props extends MovementSearchProps {
  title: string;
  closeName: string;
  hint: string;
  /** What a movement of the list is: a box to tick, or a button. */
  choice: (movement: Movement) => ReactNode;
  /** After the list; `hidden` says which movements the search hides. */
  children?: (hidden: (movement: Movement) => boolean) => ReactNode;
}

/** How long typing rests before the count is written: a screen reader reads it once. */
const pause = 500;

/** What MovementPicker and MovementReplacer share: the catalogue in groups, filtered while the athlete types. */
export function MovementSearch(props: Props) {
  const { groups, onClose, onCreate, createError, nameLength, title, closeName, hint, choice, children } = props;
  const id = useId();
  const heading = useRef<HTMLHeadingElement>(null);
  const field = useRef<HTMLInputElement>(null);
  const [query, setQuery] = useState("");
  const [opened, setOpened] = useState<ReadonlySet<string>>(new Set());
  const [newName, setNewName] = useState("");

  const key = searchKey(query);
  const hidden = ({ name }: Movement) => key !== "" && !searchKey(name).includes(key);
  const shown = groups.map((group) => ({ ...group, movements: group.movements.filter((each) => !hidden(each)) }));
  const total = groups.reduce((sum, { movements }) => sum + movements.length, 0);
  const matches = shown.reduce((sum, { movements }) => sum + movements.length, 0);

  const search = (typed: string) => {
    setQuery(typed);
    const searched = searchKey(typed);
    // A search opens the groups where it finds something; without one they are all folded.
    const found = groups.filter(({ movements }) => movements.some(({ name }) => searchKey(name).includes(searched)));
    setOpened(new Set(searched === "" ? [] : found.map(({ name }) => name)));
    const name = typed.trim();
    setNewName(name.charAt(0).toUpperCase() + name.slice(1));
  };

  const count = () => {
    const typed = query.trim();
    if (key === "") return texts("Count", String(total), String(groups.length));
    if (matches === 0) return texts("NoMatch", typed);
    if (matches === 1) return texts("Matches.One", String(total), typed);
    return texts("Matches.Other", String(matches), String(total), typed);
  };
  const status = count();
  const [announced, setAnnounced] = useState(status);
  useEffect(() => {
    const timer = setTimeout(() => setAnnounced(status), pause);
    return () => clearTimeout(timer);
  }, [status]);

  useEffect(() => {
    const opener = document.activeElement;
    heading.current?.focus();
    return () => {
      if (opener instanceof HTMLElement && opener.isConnected) opener.focus();
    };
  }, []);

  return (
    <section className="card stack" aria-labelledby={id}>
      <div className="part-bar">
        <h3 ref={heading} id={id} tabIndex={-1}>
          {title}
        </h3>
        <div className="part-tools">
          <IconButton icon="i-x" name={closeName} title={texts("Close.Short")} onClick={onClose} />
        </div>
      </div>
      <p className="hint">{hint}</p>
      <SearchField
        ref={field}
        label={texts("Search.Label")}
        hint={texts("Search.Hint")}
        value={query}
        onChange={search}
      />
      <p className="muted small num">
        <span role="status">{announced}</span>{" "}
        {key !== "" && (
          <Button
            look="ghost"
            small
            onClick={() => {
              search("");
              field.current?.focus();
            }}
          >
            {texts("Clear")}
          </Button>
        )}
      </p>
      {((key !== "" && matches === 0) || createError) && (
        <div className="stack-sm">
          <h4>{texts("New.Title")}</h4>
          <TextField
            label={texts("New.Label")}
            hint={texts("New.Hint", String(nameLength.min), String(nameLength.max))}
            error={createError}
            value={newName}
            onChange={setNewName}
            maxLength={nameLength.max}
          />
          <Button block icon="i-plus" onClick={() => onCreate(newName.trim())}>
            {texts("New.Submit")}
          </Button>
        </div>
      )}
      {matches > 0 && (
        <div className="choice-groups">
          {shown
            .filter(({ movements }) => movements.length > 0)
            .map(({ name, movements }) => (
              <ChoiceGroup
                key={name}
                name={name}
                count={movements.length}
                open={opened.has(name)}
                onToggle={(open) => {
                  const next = new Set(opened);
                  if (open) next.add(name);
                  else next.delete(name);
                  setOpened(next);
                }}
              >
                {movements.map((movement) => (
                  <li key={movement.id}>{choice(movement)}</li>
                ))}
              </ChoiceGroup>
            ))}
        </div>
      )}
      {children?.(hidden)}
    </section>
  );
}
