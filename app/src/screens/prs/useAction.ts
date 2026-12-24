import { useRef, useState } from "react";

/**
 * What a button writes. A second press does nothing until it is done, and an error goes to the frame, which says so in
 * place of the page.
 */
export function useAction() {
  const running = useRef(false);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<{ readonly error: unknown }>();
  if (failure) throw failure.error;
  function run(action: () => Promise<unknown>) {
    if (running.current) return;
    running.current = true;
    setBusy(true);
    action()
      .catch((error: unknown) => setFailure({ error }))
      .finally(() => {
        running.current = false;
        setBusy(false);
      });
  }
  return { busy, run };
}
