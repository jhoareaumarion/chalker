import { useState } from "react";
import { openInPlace } from "../../navigation";
import { say } from "./notice";

/**
 * One save at a time: a button that is busy cannot be pressed again. An error takes the place of the page, with
 * « Réessayer », as an error of a reader does.
 */
export function useSave() {
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<{ readonly error: unknown }>();
  if (failure) throw failure.error;
  const run = (work: () => Promise<unknown>) => {
    setBusy(true);
    work()
      .catch((error: unknown) => setFailure({ error }))
      .finally(() => setBusy(false));
  };
  return { busy, run };
}

/** Back to Profil, which says what was saved: the pages of the settings are closed. */
export function backToProfile(text: string) {
  openInPlace((address) => address.startsWith("/profile/"), "/profile");
  say({ page: "/profile", text });
}
