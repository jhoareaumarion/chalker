import { type ReactNode, useState } from "react";
import type { RecoveryKey } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { BACK } from "../../navigation";
import { RecoveryKeyCard } from "./RecoveryKeyCard";

export interface KeyToKeepProps {
  recoveryKey: RecoveryKey;
  kept: boolean;
  onKept: (kept: boolean) => void;
  /** The button beside « Continuer ». */
  wayOut: ReactNode;
  onContinue: () => void;
}

/** A new key, to be kept elsewhere before anything is sealed with it (2 and 2a of sauvegarde-ecrans.html). */
export function KeyToKeep({ recoveryKey, kept, onKept, wayOut, onContinue }: KeyToKeepProps) {
  const [unkept, setUnkept] = useState(false);
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Key")} />
        <p>{texts("Key.Note")}</p>
      </div>
      <RecoveryKeyCard recoveryKey={recoveryKey} />
      <Check
        checked={kept}
        onChange={(checked) => {
          onKept(checked);
          setUnkept(false);
        }}
        error={unkept ? texts("Key.NotKept") : undefined}
      >
        {texts("Key.Kept")}
      </Check>
      <ActionBar>
        {wayOut}
        <Button look="primary" onClick={() => (kept ? onContinue() : setUnkept(true))}>
          {texts("Continue")}
        </Button>
      </ActionBar>
    </div>
  );
}
