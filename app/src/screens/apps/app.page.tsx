import { useEffect, useState } from "react";
import { AccountRefused, SignInAlert } from "../../account/SignInScreens";
import { useSignIn } from "../../account/useSignIn";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { AppIcon } from "../../components/AppIcon";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Icon, type IconName } from "../../components/Icon";
import { LinkButton } from "../../components/LinkButton";
import { SectionHead } from "../../components/SectionHead";
import { BACK, openInPlace, useBack } from "../../navigation";
import { page } from "../../page";
import type { Counts } from "../../readings/automatic";
import { readings } from "../../readings/automatically";
import { missedDaysSeen } from "../../readings/reading";
import { database } from "../../storage/storage";
import { Peppy } from "../bookings/Peppy";
import { NotFound } from "../profile/NotFound";
import { brandOf, type ConnectedApp, useConnectedApps } from "./apps";
import { DisconnectQuestion } from "./DisconnectQuestion";
import { lostText, reconnectText } from "./notices";
import { Sensor } from "./Sensor";
import {
  brandText,
  brandWords,
  endedText,
  keptText,
  lastText,
  localOf,
  missedText,
  receivedText,
  shortDay,
  texts,
} from "./words";

/** Something to do before the app goes on: its button takes the width under the text. */
function ToDo({
  kind,
  title,
  note,
  children,
}: {
  kind: "warn" | "info";
  title: string;
  note: string;
  children: React.ReactNode;
}) {
  return (
    <div className={kind === "warn" ? "alert alert-warn" : "alert"} role="status">
      <Icon name={kind === "warn" ? "i-warn" : "i-info"} />
      <div className="alert-body row-main stack-sm">
        <p className="alert-title">{title}</p>
        <p>{note}</p>
        {children}
      </div>
    </div>
  );
}

const Reconnect = ({ app: { brand } }: { app: ConnectedApp }) => (
  <LinkButton block href={`#/profile/apps/${brand}/connect`}>
    {texts("Reconnect.Name", brandWords[brand].name)}
  </LinkButton>
);

/** How the last reading ended, when its date does not say it all. */
function LastReading({ app }: { app: ConnectedApp }) {
  const { brand, run, silent, readAt } = app;
  const { ended } = run;
  const { name } = brandWords[brand];
  if (!ended || run.running) return null;
  const { cut } = ended;
  if (cut === "nothing" || cut === "partial") {
    return (
      <Alert kind="warn" role="status" title={texts("Partial")}>
        <p>{texts(`Partial.${cut}`, name)}</p>
      </Alert>
    );
  }
  if (silent && readAt) {
    return (
      <ToDo kind="warn" title={texts("Silent", name)} note={texts("Silent.Note", shortDay(localOf(readAt).day), name)}>
        <Reconnect app={app} />
      </ToDo>
    );
  }
  if (ended.occasion === "first" && (cut === "offline" || cut === "unavailable")) {
    const received = receivedText(brand, ended);
    const icon: { icon?: IconName } = cut === "offline" ? { icon: "i-offline" } : {};
    return (
      <Alert kind="warn" role="status" title={texts("Cut.First")} {...icon}>
        <p>
          {received && `${received}, ${keptText(ended)}. `}
          {texts(`Cut.First.${cut}`)}
        </p>
      </Alert>
    );
  }
  if (cut === "offline" && ended.asked) {
    return (
      <Alert kind="error" icon="i-offline" role="alert" title={texts("Cut.offline")}>
        <p>{texts("Cut.offline.Note")}</p>
      </Alert>
    );
  }
  if (cut === "unavailable" && ended.asked) {
    return (
      <Alert kind="error" role="alert" title={texts("Silent", name)}>
        <p>{texts("Cut.offline.Note")}</p>
      </Alert>
    );
  }
  const said = app.missed && ended.occasion !== "first" ? null : endedText(brand, ended);
  return (
    said && (
      <Alert kind="success" role="status" title={said.title}>
        <p>{said.note}</p>
      </Alert>
    )
  );
}

function Missed({ app: { brand, missed, keptDays } }: { app: ConnectedApp }) {
  if (!missed) return null;
  const seen = async () => missedDaysSeen(await database(), brand, missed.to);
  return (
    <div className="alert alert-warn" role="status">
      <Icon name="i-warn" />
      <div className="alert-body row-main stack-sm">
        <p className="alert-title">{texts("Missed")}</p>
        <p>{missedText(brand, missed, keptDays)}</p>
        <div className="title-row">
          <Button small onClick={() => void seen()}>
            {texts("Understood")}
          </Button>
        </div>
      </div>
    </div>
  );
}

/** What has come so far of the first reading; the numbers are not announced one by one. */
function SoFar({ app: { brand }, counts }: { app: ConnectedApp; counts: Counts }) {
  return (
    <>
      <dl className="stack-sm" aria-label={texts("Received")}>
        {brandWords[brand].counts.map((name) => (
          <div key={name} className="title-row">
            <dt>{texts(`Received.${name}`)}</dt>
            <dd>
              <strong className="num">{counts[name]}</strong>
            </dd>
          </div>
        ))}
      </dl>
      <p className="muted small">{texts("GoOn")}</p>
    </>
  );
}

function Working({ app }: { app: ConnectedApp }) {
  const { brand, readAt, run } = app;
  const today = useToday();
  const first = readAt === null && run.running;
  return (
    <Card gap="sm">
      <div className="row">
        <AppIcon src={brandWords[brand].logo} />
        <span className="row-main">
          <span className="row-title">{texts("State")}</span>
          <br />
          <span className="muted small" role={first ? "status" : undefined}>
            {first
              ? texts("First")
              : readAt
                ? lastText(readAt, today)
                : texts(run.ended?.cut ? "First.NotOver" : "Row.Waiting")}
          </span>
        </span>
      </div>
      {first ? (
        <SoFar app={app} counts={first} />
      ) : (
        <>
          <Button block busy={run.running !== null} onClick={() => void readings.now(brand).catch(() => {})}>
            {texts("Now")}
          </Button>
          <p className="muted small">{texts("Now.Note")}</p>
        </>
      )}
    </Card>
  );
}

/** « Withings est en pause »: only the sign-in to Chalker is missing (9d). */
function Paused({ app: { brand } }: { app: ConnectedApp }) {
  const { busy, unfinished, start, forget } = useSignIn(() => {});
  useBack(unfinished?.end === "refused", forget);
  if (unfinished?.end === "refused")
    return <AccountRefused account={unfinished} busy={busy} onBack={forget} onAnother={() => void start(true)} />;
  return (
    <>
      {unfinished && <SignInAlert end={unfinished.end} />}
      <ToDo kind="warn" title={texts("Paused.Title", brandWords[brand].name)} note={brandText(brand, "Paused")}>
        <Button block busy={busy} onClick={() => void start()}>
          {texts("SignIn")}
        </Button>
      </ToDo>
    </>
  );
}

/** The page of an app that is connected, the same whatever the brand (2c to 2f, 4a to 7c of connecter-appli-ecrans.html). */
function Connected({ app }: { app: ConnectedApp }) {
  const { brand, status } = app;
  const { name, sensor } = brandWords[brand];
  const today = useToday();
  const [leaving, setLeaving] = useState(false);
  // What it said of the last reading was read.
  useEffect(() => () => readings.seen(brand), [brand]);
  return (
    <div className="stack">
      <BackTitle href={BACK} title={name} />
      {status === "lost" && (
        <ToDo kind="warn" title={texts("Lost")} note={lostText(app, today)}>
          <Reconnect app={app} />
        </ToDo>
      )}
      {status === "again" && (
        <ToDo kind="info" title={texts("Again")} note={`${texts("Again.Note")} ${reconnectText(app, today)}`}>
          <Reconnect app={app} />
        </ToDo>
      )}
      {status === "paused" && <Paused app={app} />}
      <Missed app={app} />
      {status === "connected" && (
        <>
          <LastReading app={app} />
          <Working app={app} />
        </>
      )}
      {sensor && <Sensor />}
      <section className="stack-sm app-connection" aria-labelledby="h-connection">
        <SectionHead id="h-connection" title={texts("Connection")} />
        <p className="muted small">{brandText(brand, "Keeps")}</p>
        <Button look="danger" block icon="i-x" onClick={() => setLeaving(true)}>
          {texts("Disconnect.Name", name)}
        </Button>
      </section>
      {leaving && <DisconnectQuestion app={app} onClose={() => setLeaving(false)} />}
    </div>
  );
}

/** Peppy is no brand with an account: its page is its own (ADR 0072). */
const App = ({ brand }: { brand: string }) => (brand === "peppy" ? <Peppy /> : <Brand brand={brand} />);

function Brand({ brand: word }: { brand: string }) {
  const brand = brandOf(word);
  const apps = useConnectedApps();
  const app = apps?.find((one) => one.brand === brand);
  // Disconnected meanwhile, or never connected: a notification of before may lead here.
  const gone = brand !== null && apps !== undefined && !app;
  useEffect(() => {
    if (gone) openInPlace((address) => address === `/profile/apps/${brand}`, "/profile");
  }, [gone, brand]);
  if (brand === null) return <NotFound />;
  return app ? <Connected key={brand} app={app} /> : null;
}

export default page("/profile/apps/:brand", App);
