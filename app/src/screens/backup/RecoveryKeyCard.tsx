import { useState } from "react";
import { phone } from "../../backup/phone";
import { groupsOf, type RecoveryKey } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";

export interface RecoveryKeyCardProps {
  recoveryKey: RecoveryKey;
  /** The window of Android that keeps a file covers the app meanwhile. */
  onSaving?: (saving: boolean) => void;
}

/** The recovery key, and what helps to keep it elsewhere (2 and 4g of sauvegarde-ecrans.html). */
export function RecoveryKeyCard({ recoveryKey, onSaving }: RecoveryKeyCardProps) {
  const [said, setSaid] = useState("");
  const copy = () =>
    phone.copyKey().then(
      () => setSaid(texts("Key.Copied")),
      () => setSaid(""),
    );
  const save = async () => {
    onSaving?.(true);
    try {
      const { saved } = await phone.saveKey({ name: texts("Key.FileName") });
      setSaid(saved ? texts("Key.Saved") : "");
    } catch {
      setSaid(texts("Key.NotSaved"));
    }
    onSaving?.(false);
  };
  return (
    <>
      <Card gap="sm">
        <p className="recovery-key num" translate="no">
          {groupsOf(recoveryKey).map((group, at) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: the groups never move.
            <span key={at}>{group} </span>
          ))}
        </p>
        <div className="recovery-key-actions">
          <Button icon="i-copy" onClick={() => void copy()}>
            {texts("Key.Copy")}
          </Button>
          <Button icon="i-down" onClick={() => void save()}>
            {texts("Key.File")}
          </Button>
        </div>
        <p className="muted small" role="status">
          {said}
        </p>
      </Card>
      <Alert kind="warn" title={texts("Key.Keep")}>
        <p>{texts("Key.Keep.Note")}</p>
      </Alert>
    </>
  );
}
