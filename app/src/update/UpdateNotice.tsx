import { type ReactNode, useEffect, useRef } from "react";
import { Button } from "../components/Button";
import { Count } from "../components/Count";
import { classes } from "../components/classes";
import { Icon, type IconName } from "../components/Icon";
import { ProgressBar } from "../components/ProgressBar";
import { focusTitle } from "../navigation";
import { sessionInProgress } from "../sessionInProgress";
import { useStore } from "../store";
import { reader } from "../texts/texts";
import updateFr from "../texts/update.fr.json";
import type { Offer } from "./offer";
import { update } from "./update";

const texts = reader(updateFr);

/** The offer of an important version, on Accueil and nowhere else; never during a session. */
export function UpdateNotice() {
  const offer = useStore(update);
  const busy = useStore(sessionInProgress);
  // The button that was pressed has gone with its banner: the focus goes to the title.
  const box = useRef<HTMLDivElement>(null);
  const pressed = useRef(false);
  // biome-ignore lint/correctness/useExhaustiveDependencies: after each change of the state.
  useEffect(() => {
    if (pressed.current && !box.current?.contains(document.activeElement)) focusTitle();
    pressed.current = false;
  }, [offer.state]);
  if (busy || offer.state === "none") return null;
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions lint/a11y/useKeyWithClickEvents: only notes that a button was pressed.
    <div
      ref={box}
      onClick={() => {
        pressed.current = true;
      }}
    >
      <UpdateBanner
        offer={offer}
        onStart={() => void update.start()}
        onLater={update.later}
        onRestart={() => void update.restart()}
      />
    </div>
  );
}

export interface UpdateBannerProps {
  offer: Exclude<Offer, { state: "none" }>;
  onStart: () => void;
  onLater: () => void;
  onRestart: () => void;
}

/** Each state of the offer (appli-android-ecrans.html, 2a to 2f). */
export function UpdateBanner({ offer, onStart, onLater, onRestart }: UpdateBannerProps) {
  const answers = (text: string, onClick: () => void) => (
    <div className="title-row">
      <Button small look="ghost" onClick={onLater}>
        {texts("Later")}
      </Button>
      <Button small onClick={onClick}>
        {text}
      </Button>
    </div>
  );
  switch (offer.state) {
    case "offered":
      return (
        <Banner role="status" icon="i-down" title={texts("Offered")}>
          <p className="small">{texts("Offered.Note")}</p>
          {answers(texts("Update"), onStart)}
        </Banner>
      );
    case "downloading": {
      const done = megabytes(offer.done);
      const total = megabytes(offer.total);
      return (
        // Without a role: the figures are not said one after the other.
        <Banner
          icon="i-down"
          title={texts("Downloading")}
          count={offer.total > 0 && <Count>{texts("Downloading.Count", done, total)}</Count>}
        >
          {offer.total > 0 && (
            <ProgressBar value={offer.done} max={offer.total} name={texts("Downloading.Name", done, total)} />
          )}
          <p className="small">{texts("Downloading.Note")}</p>
        </Banner>
      );
    }
    case "ready":
      return (
        <Banner role="status" icon="i-check" title={texts("Ready")}>
          <p className="small">{texts("Ready.Note")}</p>
          {answers(texts("Restart"), onRestart)}
        </Banner>
      );
    case "failed":
      return (
        <Banner role="alert" error icon="i-warn" title={texts("Failed")}>
          <p className="small">{texts(offer.network ? "Failed.Network" : "Failed.Other")}</p>
          {answers(texts("Again"), onStart)}
        </Banner>
      );
  }
}

const megabytes = (bytes: number) => String(Math.round(bytes / 1e6));

interface BannerProps {
  role?: "status" | "alert";
  error?: boolean;
  icon: IconName;
  title: string;
  count?: ReactNode;
  children: ReactNode;
}

/** An Alert with its answers under its text. */
function Banner({ role, error, icon, title, count, children }: BannerProps) {
  const heading = (
    <p>
      <strong>{title}</strong>
    </p>
  );
  return (
    <div className={classes("alert", error && "alert-error")} role={role}>
      <Icon name={icon} />
      <div className="alert-body row-main stack-sm">
        {count ? (
          <div className="title-row">
            {heading}
            {count}
          </div>
        ) : (
          heading
        )}
        {children}
      </div>
    </div>
  );
}
