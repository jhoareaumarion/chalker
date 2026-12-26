import { useEffect } from "react";
import { places } from "../../navigation";
import { store, useStore } from "../../store";

// What a page says once after a save, as the site does after its redirect: it goes when the athlete leaves the page.

interface Notice {
  readonly page: "/profile" | "/profile/weight";
  readonly title?: string;
  readonly text: string;
  /** Said where the athlete is: the page does not go back to its top. */
  readonly stays?: boolean;
}

const notice = store<Notice | null>(null);

places.subscribe(() => {
  const held = notice.get();
  if (held && places.get().at(-1)?.address !== held.page) notice.set(null);
});

/** After the page is opened: opening another one forgets it. */
export const say = (said: Notice) => notice.set(said);

/** The notice of this page, at its top. */
export function useNotice(page: Notice["page"]): Pick<Notice, "title" | "text"> | null {
  const held = useStore(notice);
  const said = held?.page === page ? held : null;
  useEffect(() => {
    if (said && !said.stays) scrollTo(0, 0);
  }, [said]);
  return said;
}
