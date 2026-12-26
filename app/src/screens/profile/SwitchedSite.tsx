import { useEffect, useState } from "react";
import { openSite } from "../../account/account";
import { backing } from "../../backup/automatically";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { BACK, open } from "../../navigation";
import { useStore } from "../../store";
import { dayOf, dayText, texts } from "../../switch/words";
import { Facts } from "../import/Facts";

export interface SwitchedSiteProps {
  switchedAt: string;
  deletionFrom: string | null;
  /** The copy that this logbook has of the site; null when it was restored without one. */
  copy: { readonly copiedAt: string; readonly sessions: number } | null;
}

/** « Carnet du site » once the app is the logbook: no import any more (10a and 10c). */
export function SwitchedSite({ switchedAt, deletionFrom, copy }: SwitchedSiteProps) {
  const today = useToday();
  const isDue = deletionFrom !== null && today >= deletionFrom;
  const waits = useNoBackupSince(switchedAt) && isDue;
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Done.Site")} />
        <p>{texts("Site.Since", dayOf(switchedAt))}</p>
      </div>
      {waits ? (
        <Alert title={texts("Site.Still")}>
          <p>{texts("Site.Still.Note")}</p>
          <div className="title-row">
            <Button small onClick={backUp}>
              {texts("Site.Still.Do")}
            </Button>
          </div>
        </Alert>
      ) : (
        <>
          <Card gap="sm">
            <Facts
              items={[
                ...(copy
                  ? [
                      { term: texts("Site.Copy"), value: dayOf(copy.copiedAt) },
                      { term: texts("Site.Sessions"), value: String(copy.sessions) },
                    ]
                  : []),
                ...(deletionFrom
                  ? [{ term: texts("Site.Deletion"), value: texts("Site.Deletion.From", dayText(deletionFrom)) }]
                  : []),
              ]}
            />
          </Card>
          <p className="muted">{texts("Site.Missing")}</p>
          <Button block onClick={() => void openSite()}>
            {texts("Site.Open")}
          </Button>
        </>
      )}
    </div>
  );
}

/** Its page says how it goes, and turns them on when they are off. */
function backUp() {
  const { on } = backing.get();
  if (on) void backing.now();
  open(on ? "/profile/backups" : "/profile/backups/on");
}

/** The homelab has received none since; false as long as it has not said. */
function useNoBackupSince(instant: string): boolean {
  const { last } = useStore(backing);
  const [none, setNone] = useState(false);
  const received = last?.receivedAt;
  useEffect(() => {
    let onScreen = true;
    const isSince = (at: string) => Date.parse(at) > Date.parse(instant);
    if (received !== undefined && isSince(received)) {
      setNone(false);
      return;
    }
    void backing.list().then((all) => {
      if (onScreen) setNone(all !== null && !all.some(({ receivedAt }) => isSince(receivedAt)));
    });
    return () => {
      onScreen = false;
    };
  }, [received, instant]);
  return none;
}
