import type { ReactNode } from "react";
import { signIn } from "../../account/account";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { Count } from "../../components/Count";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { ProgressBar } from "../../components/ProgressBar";
import { Row } from "../../components/Row";
import { logbookBegun } from "../../logbook";
import { useBack } from "../../navigation";
import { restore } from "../../restore/restore";
import type { RestoreState, RestoreStep } from "../../restore/restoring";
import { lastLine, summaryLines, texts } from "../../restore/words";
import { megabytes } from "../../site-copy/copying";
import { eraseText, figureLines, moment } from "../../site-copy/words";
import { update } from "../../update/update";
import { AppsToReconnect } from "../apps/AppsToReconnect";
import { Facts } from "../import/Facts";
import { useScreenOn } from "../import/useScreenOn";

// What a restore comes to, wherever the file is from (5h to 6c of sauvegarde-ecrans.html).

const Screen = ({ title, children }: { title: string; children: ReactNode }) => (
  <div className="stack">
    <h1>{title}</h1>
    {children}
  </div>
);

/** `file`: nothing is downloaded, the file is on the phone. */
export function Running({ step, file }: { step: RestoreStep; file: boolean }) {
  useScreenOn();
  useBack(true, () => {}); // « Arrêter » is the way out
  return (
    <div className="stack">
      <div className="stack-sm">
        <h1>{texts("Running")}</h1>
        <p>{texts("Running.Note")}</p>
      </div>
      {step.step === "download" ? (
        <Download {...step} />
      ) : (
        <List>
          {!file && <Row title={texts("Download")} note={texts("Download.Done")} end={<Icon name="i-check" />} />}
          <Row busy title={texts("Open")} note={texts("Open.Now")} />
        </List>
      )}
      <p className="muted">{texts("Running.Unchanged")}</p>
      <ActionBar>
        <Button look="ghost" disabled={step.step === "place"} onClick={restore.leave}>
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
    <Card gap="sm">
      <div className="title-row">
        <p>
          <strong>{texts("Download")}</strong>
        </p>
        {step.total > 0 && <Count>{texts("Download.Count", received, all)}</Count>}
      </div>
      <ProgressBar value={step.done} max={Math.max(1, step.total)} name={texts("Download.Name", received, all)} />
    </Card>
  );
}

/** Before a backup takes the place of a logbook, when both are known (6c). */
export function ReplaceQuestion({
  here,
  there,
  lost,
  onClose,
}: Extract<RestoreState, { at: "question" }> & { onClose: () => void }) {
  const entries = lost && (lost.sessions + lost.others + lost.drafts > 0 || lost.run);
  const erased = entries ? eraseText(lost, "Backup") : null;
  return (
    <ConfirmDialog
      open
      onClose={onClose}
      title={texts("Replace")}
      confirm={{
        text: texts(lost ? "Replace.Do" : "Replace.Same"),
        look: lost ? "danger-solid" : "primary",
        onClick: () => void restore.confirm(),
      }}
    >
      <Card gap="sm">
        <p className="label">{texts("Replace.Here")}</p>
        <Facts items={summaryLines(here)} />
      </Card>
      <Card gap="sm">
        <p className="label">{texts("Replace.There")}</p>
        <Facts items={summaryLines(there)} />
      </Card>
      {erased ? (
        <Alert kind="warn" title={erased.title}>
          <p>{[erased.note, lost?.received && texts("Replace.Received.Too")].filter(Boolean).join(" ")}</p>
        </Alert>
      ) : lost ? (
        <Alert kind="warn" title={texts("Replace.Received")}>
          <p>{texts("Replace.Received.Note")}</p>
        </Alert>
      ) : (
        <p>{texts("Replace.Nothing")}</p>
      )}
    </ConfirmDialog>
  );
}

export interface FailedProps {
  problem: Extract<RestoreState, { at: "failed" }>["problem"];
  onAgain: () => void;
  /** To another one, or to the start when there is no list. */
  onOther: () => void;
  onLater: () => void;
  /** A file that the athlete kept: the other one is another file. */
  file: boolean;
}

export function Failed({ problem, onAgain, onOther, onLater, file }: FailedProps) {
  useBack(true, onLater);
  const other = texts(file ? "OtherFile" : "OtherDate");
  if (problem === "newer") {
    return (
      <Screen title={texts("Newer")}>
        <Alert kind="warn" icon="i-down" title={texts("Newer.Title")}>
          <p>{texts("Newer.Note")}</p>
        </Alert>
        <ActionBar>
          <Button look="ghost" onClick={onOther}>
            {other}
          </Button>
          <Button look="primary" onClick={() => void update.start()}>
            {texts("Update")}
          </Button>
        </ActionBar>
      </Screen>
    );
  }
  if (problem === "damaged") {
    return (
      <Screen title={texts("Damaged")}>
        <Alert kind="error" role="alert" title={texts("Damaged.Title")}>
          <p>{texts("Damaged.Note")}</p>
        </Alert>
        <ActionBar>
          <Button look="ghost" onClick={onLater}>
            {texts("Back")}
          </Button>
          <Button look="primary" onClick={onOther}>
            {other}
          </Button>
        </ActionBar>
      </Screen>
    );
  }
  const signInAgain = async () => {
    if ((await signIn()).end === "signed-in") onOther();
  };
  const [text, does] =
    problem === "signedOut"
      ? ([texts("SignIn"), () => void signInAgain()] as const)
      : problem === "gone"
        ? ([texts("OtherDate"), onOther] as const)
        : ([texts("Again"), onAgain] as const);
  return (
    <Screen title={texts("Failed")}>
      <Alert
        kind="error"
        role="alert"
        title={texts(`Failed.${problem}`)}
        {...(problem === "network" && { icon: "i-offline" })}
      >
        <p>{texts(`Failed.${problem}.Note`)}</p>
      </Alert>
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

/** `receivedAt` is null for a file whose date nobody knows: one that the athlete kept. */
export function Restored({
  figures,
  last,
  backups,
  receivedAt,
}: Extract<RestoreState, { at: "restored" }> & { receivedAt: string | null }) {
  const home = () => {
    restore.leave();
    logbookBegun();
  };
  useBack(true, home);
  return (
    <Screen title={texts("Restored")}>
      <Alert
        kind="success"
        role="status"
        title={receivedAt === null ? texts("Restored.File") : texts("Restored.Of", moment(receivedAt))}
      >
        <p>{texts("Restored.All")}</p>
      </Alert>
      <Card gap="sm">
        <Facts items={[...figureLines(figures, ["sessions", "prs", "skills"]), ...lastLine(last)]} />
      </Card>
      <ul className="card facts">
        <li>
          <Icon name="i-info" />
          <span>
            <strong>{texts(receivedAt === null ? "After.File" : "After")}</strong> {texts("After.Note")}
          </span>
        </li>
        {backups !== null && (
          <li>
            <Icon name={backups === "off" ? "i-warn" : "i-lock"} />
            <span>
              <strong>{texts("Backups")}</strong> {texts(`Backups.${backups}`)}
            </span>
          </li>
        )}
        <AppsToReconnect />
      </ul>
      <ActionBar>
        <Button look="primary" onClick={home}>
          {texts("Home")}
        </Button>
      </ActionBar>
    </Screen>
  );
}
