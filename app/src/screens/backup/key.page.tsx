import { useEffect, useRef, useState } from "react";
import { backing } from "../../backup/automatically";
import { phone } from "../../backup/phone";
import { type RecoveryKey, readRecoveryKey } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Field } from "../../components/Field";
import { BACK, back } from "../../navigation";
import { page } from "../../page";
import { RecoveryKeyCard } from "./RecoveryKeyCard";

/** The key again, once Android has unlocked the phone (4f and 4g of sauvegarde-ecrans.html). */
function Key() {
  const [key, setKey] = useState<RecoveryKey | null>(null);
  const [lost, setLost] = useState(false);
  const saving = useRef(false);

  useEffect(() => {
    let left = false;
    phone.showKey({ title: texts("Unlock") }).then(
      ({ key }) => {
        if (left) void phone.hideKey();
        else setKey(key as RecoveryKey);
      },
      (error: { code?: string }) => {
        if (left) return;
        if (error.code === "no-key") setLost(true);
        else back();
      },
    );
    return () => {
      left = true;
      void phone.hideKey().catch(() => {});
    };
  }, []);

  // Someone else may open the app next.
  const shown = key !== null;
  useEffect(() => {
    if (!shown) return;
    const leave = () => {
      if (document.visibilityState === "hidden" && !saving.current) back();
    };
    document.addEventListener("visibilitychange", leave);
    return () => document.removeEventListener("visibilitychange", leave);
  }, [shown]);

  if (lost) return <TypeKey />;
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Key")} />
        <p>{texts("Key.Note")}</p>
      </div>
      {key && (
        <RecoveryKeyCard
          recoveryKey={key}
          onSaving={(now) => {
            saving.current = now;
          }}
        />
      )}
    </div>
  );
}

/** The Android Keystore lost it: the athlete has it elsewhere. */
function TypeKey() {
  const [typed, setTyped] = useState("");
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const field = useRef<HTMLInputElement>(null);
  useEffect(() => void phone.typeKey().catch(() => {}), []);

  const refuse = (why: string) => {
    setError(why);
    field.current?.focus();
  };
  const keep = async () => {
    const key = readRecoveryKey(typed);
    if (!key) return refuse(texts("Type.Wrong"));
    setBusy(true);
    try {
      await backing.keepKey(key);
      back();
    } catch {
      setBusy(false);
      refuse(texts("Type.Failed"));
    }
  };
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (!busy) void keep();
      }}
    >
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Key")} />
        <p>{texts("NoKey.Note")}</p>
      </div>
      <Field label={texts("Type.Label")} hint={texts("Check.Hint")} error={error}>
        {(control) => (
          <input
            {...control}
            ref={field}
            className="input input-num"
            type="text"
            value={typed}
            onChange={(event) => {
              setTyped(event.target.value);
              setError(undefined);
            }}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
          />
        )}
      </Field>
      <Button type="submit" block look="primary" busy={busy}>
        {texts("Type.Keep")}
      </Button>
      <p className="muted small">{texts("NoKey.Lost")}</p>
    </form>
  );
}

export default page("/profile/backups/key", Key);
