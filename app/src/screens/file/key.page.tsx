import { useEffect, useState } from "react";
import { phone } from "../../backup/phone";
import { groupsOf, newRecoveryKey, type RecoveryKey } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { Button } from "../../components/Button";
import { copies } from "../../files/files";
import { back, close, focusTitle, useBack } from "../../navigation";
import { page } from "../../page";
import { CheckKey } from "../backup/CheckKey";
import { KeyToKeep } from "../backup/KeyToKeep";

/**
 * The key, before the first file of a phone that never made a backup: screens 2 and 2b of sauvegarde-ecrans.html. The
 * backups stay off.
 */
function NewKey() {
  const [key, setKey] = useState<RecoveryKey | null>(null);
  const [kept, setKept] = useState(false);
  const [checking, setChecking] = useState(false);

  useEffect(() => {
    let left = false;
    phone.setUpKey({ candidate: newRecoveryKey(), title: texts("Unlock") }).then(
      ({ key }) => {
        if (left) void phone.hideKey();
        else setKey(key as RecoveryKey);
      },
      () => {
        if (!left) back();
      },
    );
    return () => {
      left = true;
      void phone.hideKey().catch(() => {});
    };
  }, []);

  const go = (next: boolean) => {
    setChecking(next);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  useBack(checking, () => go(false));
  // Once it is there, the title takes the focus as that of a page does.
  const shown = key !== null;
  useEffect(() => {
    if (shown) focusTitle();
  }, [shown]);

  if (!key) return null;
  if (checking) {
    return (
      <CheckKey
        groups={groupsOf(key)}
        busy={false}
        onBack={() => go(false)}
        onChecked={() => {
          // Not `back`, which shows the key again from here.
          close();
          void copies.save("protected");
        }}
      />
    );
  }
  return (
    <KeyToKeep
      recoveryKey={key}
      kept={kept}
      onKept={setKept}
      wayOut={
        <Button look="ghost" onClick={back}>
          {texts("Cancel")}
        </Button>
      }
      onContinue={() => go(true)}
    />
  );
}

export default page("/profile/file/key", NewKey, { alone: true });
