import { useRef, useState } from "react";
import { openInPlace } from "../../navigation";
import { say } from "./notice";

/**
 * What a button writes. A second press does nothing until it is done. A write that fails leaves the form as it is, with
 * what was chosen: `failed` has it say so.
 */
export function useSave() {
  const running = useRef(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const run = (work: () => Promise<unknown>) => {
    if (running.current) return;
    running.current = true;
    setBusy(true);
    setFailed(false);
    work()
      .catch(() => setFailed(true))
      .finally(() => {
        running.current = false;
        setBusy(false);
      });
  };
  return { busy, failed, run };
}

/** Back to Profil, which says what was saved: the pages of the settings are closed. */
export function backToProfile(text: string) {
  openInPlace((address) => address.startsWith("/profile/"), "/profile");
  say({ page: "/profile", text });
}
