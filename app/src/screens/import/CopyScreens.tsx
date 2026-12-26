import type { ReactNode } from "react";
import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Count } from "../../components/Count";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { ProgressBar } from "../../components/ProgressBar";
import { Row } from "../../components/Row";
import { Tag } from "../../components/Tag";
import { allMovements } from "../../data/shared";
import type { CopyStep } from "../../site-copy/copy";
import { type CopyState, megabytes } from "../../site-copy/copying";
import { differenceLines, failureText, sessionLine, texts } from "../../site-copy/words";
import type { Database } from "../../storage/database";
import { type CopyDifference, sessions } from "../../storage/tables";
import { partTexts, skillsetName } from "../../texts/texts";
import { update } from "../../update/update";
import { Facts } from "./Facts";
import { useScreenOn } from "./useScreenOn";

// What the two ways of copying the site show alike: the import, and the switch (src/screens/switch/).

export const Screen = ({ title, children }: { title: string; children: ReactNode }) => (
  <div className="stack">
    <h1>{title}</h1>
    {children}
  </div>
);

/** 3 and 3a of carnet-du-site-ecrans.html. */
export function Running({ step, onStop }: { step: CopyStep | { readonly step: "place" }; onStop: () => void }) {
  useScreenOn();
  return (
    <div className="stack">
      <div className="stack-sm">
        <h1>{texts("Copying")}</h1>
        <p>{texts("Copying.Note")}</p>
      </div>
      {step.step === "download" ? <Download {...step} /> : <Checking />}
      <p className="muted">{texts("Copying.Unchanged")}</p>
      <ActionBar>
        <Button look="ghost" disabled={step.step === "place"} onClick={onStop}>
          {texts("Stop")}
        </Button>
      </ActionBar>
    </div>
  );
}

function Download(step: { done: number; total: number }) {
  const { done, total } = megabytes(step);
  const [received, all] = [String(done), String(total)];
  return (
    <>
      <Card gap="sm">
        <div className="title-row">
          <p>
            <strong>{texts("Download")}</strong>
          </p>
          <Count>{texts("Download.Count", received, all)}</Count>
        </div>
        <ProgressBar value={step.done} max={Math.max(1, step.total)} name={texts("Download.Name", received, all)} />
      </Card>
      <p className="muted">{texts("Download.Next")}</p>
    </>
  );
}

function Checking() {
  return (
    <List>
      <Row title={texts("Download")} note={texts("Download.Done")} end={<Icon name="i-check" />} />
      <Row busy title={texts("Check")} note={texts("Check.Now")} />
    </List>
  );
}

export interface FailedProps {
  failure: Extract<CopyState, { at: "failed" }>;
  onLater: () => void;
  onAgain: () => void;
  onSignIn: (another: boolean) => void;
}

/** 4 of carnet-du-site-ecrans.html. */
export function Failed({ failure, onLater, onAgain, onSignIn }: FailedProps) {
  const { title, note } = failureText(failure);
  const { problem } = failure;
  const [text, does] =
    problem === "version"
      ? ([texts("Update"), () => void update.start()] as const)
      : problem === "signedOut"
        ? ([texts("SignIn"), () => onSignIn(false)] as const)
        : problem === "refused"
          ? ([texts("OtherAccount"), () => onSignIn(true)] as const)
          : ([texts("Again"), onAgain] as const);
  return (
    <Screen title={texts("Failed")}>
      <Alert kind="error" role="alert" title={title} {...(problem === "network" && { icon: "i-offline" })}>
        <p>{[note, texts("Failed.Nothing")].filter(Boolean).join(" ")}</p>
      </Alert>
      <p className="muted">{texts("Failed.Again")}</p>
      <ActionBar>
        <Button look="ghost" onClick={onLater}>
          {texts("Later")}
        </Button>
        <Button look="primary" onClick={does}>
          {text}
        </Button>
      </ActionBar>
    </Screen>
  );
}

/** Each area that is not the same, with the figures of both sides. */
export const DifferenceCards = ({ differences }: { differences: readonly CopyDifference[] }) =>
  differences.map((difference) => (
    <Card gap="sm" key={difference.area}>
      <div className="title-row">
        <p className="label">{texts(`Area.${difference.area}`)}</p>
        <Tag look="error">{texts("Difference")}</Tag>
      </div>
      <Facts items={differenceLines(difference)} />
    </Card>
  ));

/** The last session that was done: at a glance, whether one is missing. */
export const LastSession = ({ line, note }: { line: string; note: string }) => (
  <Card gap="sm">
    <p className="label">{texts("Last")}</p>
    <p>{line}</p>
    <p className="muted small">{note}</p>
  </Card>
);

/** « Sam. 19 déc. 2026 · Back squat, AMRAP 12′ »: the last one that was done, null without one. */
export async function readLastSession(data: Database): Promise<string | null> {
  const latest =
    "id = (select id from sessions where is_planned = 0 order by performed_on desc, performed_at desc, created_at desc limit 1)";
  const [last] = await data.all(sessions, latest);
  return last ? sessionLine(last, await allMovements(data), partTextOfTheApp) : null;
}

export const partTextOfTheApp = { ...catalogues, text: partTexts, skillsetName, warmupEnabled: true };
