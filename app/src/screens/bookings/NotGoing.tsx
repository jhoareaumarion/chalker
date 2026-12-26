import { useEffect, useState } from "react";
import { goingAgain, notGoing } from "../../bookings/going";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { focusTitle, places } from "../../navigation";
import type { Booking } from "../../rules/bookings";
import { database } from "../../storage/storage";
import { store, useStore } from "../../store";
import { texts } from "./words";

/** The class just taken away, on the page where it was; `ids` null when that failed. */
interface Said {
  readonly page: string | undefined;
  readonly ids: readonly string[] | null;
}

const said = store<Said | null>(null);
const here = () => places.get().at(-1)?.address;

places.subscribe(() => {
  const held = said.get();
  if (held && here() !== held.page) said.set(null);
});

/** Once the page that says it is open. */
export const sayNotGoing = (ids: readonly string[] | null) => said.set({ page: here(), ids });

/** « Je n'y vais plus », with nothing prepared: the class goes at once, and can be put back. */
export function NotGoingButton({ booking }: { booking: Booking }) {
  const [busy, setBusy] = useState(false);
  const leave = async () => {
    setBusy(true);
    try {
      sayNotGoing(await notGoing(await database(), booking));
    } catch {
      setBusy(false);
      sayNotGoing(null);
    }
  };
  return (
    <Button small look="ghost" busy={busy} name={texts("NotGoing.Name", booking.name)} onClick={() => void leave()}>
      {texts("NotGoing")}
    </Button>
  );
}

/** What was taken away, at the top of the page until it is left (3a of cours-peppy.html). */
export function NotGoingNotice({ page }: { page: string }) {
  const held = useStore(said);
  const mine = held?.page === page ? held : null;
  useEffect(() => {
    if (!mine) return;
    // The card that was pressed has gone.
    scrollTo(0, 0);
    focusTitle();
  }, [mine]);
  if (!mine) return null;
  const { ids } = mine;
  if (!ids) {
    return (
      <Alert kind="error" role="alert" title={texts("NotGoing.Failed")}>
        <p>{texts("NotGoing.Failed.Note")}</p>
      </Alert>
    );
  }
  const undo = async () => {
    try {
      await goingAgain(await database(), ids);
      said.set(null);
      focusTitle();
    } catch {
      said.set({ page, ids: null });
    }
  };
  return (
    <div className="alert alert-success" role="status">
      <Icon name="i-check" />
      <div className="alert-body row-main stack-sm">
        <p className="alert-title">{texts("NotGoing.Done")}</p>
        <p>{texts("NotGoing.Done.Note")}</p>
        <div className="title-row">
          <Button small onClick={() => void undo()}>
            {texts("NotGoing.Undo")}
          </Button>
        </div>
      </div>
    </div>
  );
}
