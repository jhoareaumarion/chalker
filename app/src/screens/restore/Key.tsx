import { useEffect, useRef, useState } from "react";
import { phone } from "../../backup/phone";
import { groupsOf, type RecoveryKey, readRecoveryKey } from "../../backup/recovery-key";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { Field } from "../../components/Field";
import { BACK } from "../../navigation";
import { keyError, texts } from "../../restore/words";

export interface KeyProps {
  /** « Sauvegarde du 23 déc. 2026 à 03:12. » */
  of: string;
  typed: string;
  onTyped: (typed: string) => void;
  /** The key that was typed does not open it. */
  wrong: boolean;
  /** That of this phone does not. */
  other: boolean;
  onKey: (key: RecoveryKey) => void;
  onLost: () => void;
}

/** The key, typed, pasted or read from its file (5d to 5f of sauvegarde-ecrans.html). */
export function Key({ of, typed, onTyped, wrong, other, onKey, onLost }: KeyProps) {
  const [error, setError] = useState<string | undefined>(wrong ? texts("Key.Wrong") : undefined);
  const [refused, setRefused] = useState(wrong);
  const field = useRef<HTMLTextAreaElement>(null);
  // Android takes no picture of it, and the keyboard learns nothing.
  useEffect(() => {
    void phone.typeKey().catch(() => {});
    return () => void phone.hideKey().catch(() => {});
  }, []);

  const refuse = (why: string) => {
    setError(why);
    field.current?.focus();
  };
  const submit = () => {
    setRefused(false);
    const key = readRecoveryKey(typed);
    if (key) onKey(key);
    else refuse(keyError(typed) ?? texts("Key.Typo"));
  };
  const openFile = async () => {
    try {
      const { text } = await phone.openKeyFile();
      if (text === undefined) return;
      const key = readRecoveryKey(text);
      if (!key) return refuse(texts("Key.File.None"));
      onTyped(groupsOf(key).join(" "));
      setError(undefined);
    } catch {
      refuse(texts("Key.File.Failed"));
    }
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
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Key")} />
        {of && <p>{of}</p>}
        {other && <p>{texts("Key.Other")}</p>}
      </div>
      {refused && (
        <Alert kind="error" role="alert" title={texts("Key.Nothing")}>
          <p>{texts("Key.Nothing.Note")}</p>
        </Alert>
      )}
      <Field label={texts("Key.Label")} hint={texts("Key.Hint")} error={error}>
        {(control) => (
          <textarea
            {...control}
            ref={field}
            className="textarea textarea-sm"
            value={typed}
            onChange={(event) => {
              onTyped(event.target.value);
              setError(undefined);
            }}
            // A key has no lines.
            onKeyDown={(event) => {
              if (event.key !== "Enter") return;
              event.preventDefault();
              submit();
            }}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
          />
        )}
      </Field>
      <ButtonRow>
        <Button icon="i-down" onClick={() => void openFile()}>
          {texts("Key.File")}
        </Button>
        <Button look="ghost" onClick={onLost}>
          {texts("Key.Lost")}
        </Button>
      </ButtonRow>
      <ActionBar>
        <Button type="submit" look="primary">
          {texts("Restore")}
        </Button>
      </ActionBar>
    </form>
  );
}
