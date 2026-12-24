import { useRef, useState } from "react";
import { typedSymbols } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Field } from "../../components/Field";
import { BACK } from "../../navigation";

/** Two groups out of six, never the same twice, in their order. */
export function twoOf(count: number, random = Math.random): number[] {
  const first = Math.floor(random() * count);
  const second = (first + 1 + Math.floor(random() * (count - 1))) % count;
  return [first, second].toSorted((a, b) => a - b);
}

export interface CheckKeyProps {
  groups: readonly string[];
  busy: boolean;
  onBack: () => void;
  onChecked: () => void;
}

/** That the key was kept, before anything is sealed with it (2b and 2c of sauvegarde-ecrans.html). */
export function CheckKey({ groups, busy, onBack, onChecked }: CheckKeyProps) {
  const [asked] = useState(() => twoOf(groups.length));
  const [typed, setTyped] = useState<Record<number, string>>({});
  const [wrong, setWrong] = useState<readonly number[]>([]);
  const form = useRef<HTMLFormElement>(null);

  const check = () => {
    const mistakes = asked.filter((at) => typedSymbols(typed[at] ?? "") !== groups[at]);
    setWrong(mistakes);
    const [first] = mistakes;
    if (first === undefined) return onChecked();
    form.current?.querySelectorAll("input")[asked.indexOf(first)]?.focus();
  };
  return (
    <form
      ref={form}
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (!busy) check();
      }}
    >
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Check")} />
        <p>{texts("Check.Note")}</p>
      </div>
      {asked.map((at) => (
        <Field
          key={at}
          label={texts("Check.Group", String(at + 1))}
          error={wrong.includes(at) ? texts("Check.Wrong", String(at + 1)) : undefined}
        >
          {(control) => (
            <input
              {...control}
              className="input input-num input-w6"
              type="text"
              maxLength={4}
              value={typed[at] ?? ""}
              onChange={(event) => {
                setTyped({ ...typed, [at]: event.target.value });
                setWrong(wrong.filter((other) => other !== at));
              }}
              autoComplete="off"
              autoCapitalize="characters"
              spellCheck={false}
            />
          )}
        </Field>
      ))}
      <p className="hint">{texts("Check.Hint")}</p>
      <ActionBar>
        <Button look="ghost" disabled={busy} onClick={onBack}>
          {texts("Check.Back")}
        </Button>
        <Button type="submit" look="primary" icon="i-check" busy={busy}>
          {texts("Check.Done")}
        </Button>
      </ActionBar>
    </form>
  );
}
