import { useEffect, useState } from "react";
import { HomelabError } from "../../account/account";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { moment } from "../../site-copy/words";
import { useStore } from "../../store";
import { appSwitch, where } from "../../switch/switch";
import type { Passage } from "../../switch/switching";
import { changedText, checkedText, dayText, texts } from "../../switch/words";
import { Screen } from "../import/CopyScreens";
import { Actions, Fact, SignedOut, Titled } from "./parts";

export interface ConfirmProps {
  passage: Passage;
  onLater: () => void;
  onCopyAgain: () => void;
}

/** The switch, asked once (7), and what may stop it (7a, 7b and the table of the failures). */
export function Confirm({ passage: { row, backup, next }, onLater, onCopyAgain }: ConfirmProps) {
  const asking = useStore(appSwitch.asking);
  const deletionFrom = useStore(where)?.site.deletionFrom ?? null;
  const [problem, setProblem] = useState<"offline" | "unavailable" | "signedOut" | null>(null);
  const title = texts("Confirm");
  const ask = () => {
    setProblem(null);
    // The day that a switch would give moves at midnight, and only the site knows it.
    where.ask().catch((error: unknown) => {
      const why = error instanceof HomelabError ? error.problem : null;
      setProblem(why === "offline" ? "offline" : why === "signed-out" ? "signedOut" : "unavailable");
    });
  };
  useEffect(ask, []);

  if (asking === "signedOut" || problem === "signedOut") {
    return (
      <SignedOut
        title={title}
        onLater={onLater}
        onSignedIn={() => {
          ask();
          if (asking === "signedOut") void appSwitch.confirm();
        }}
      />
    );
  }
  if (asking === "changed") {
    return (
      <Titled title={title}>
        <Alert kind="warn" role="status" title={texts("Changed")}>
          <p>{changedText(row.copiedAt)}</p>
        </Alert>
        <p className="muted">{texts("Changed.Key")}</p>
        <Actions onLater={onLater}>
          <Button look="primary" onClick={onCopyAgain}>
            {texts("CopyAgain")}
          </Button>
        </Actions>
      </Titled>
    );
  }
  // Asked, and nobody knows how it ended: the only thing to do is to ask again.
  if (next === "ask" && asking !== "unavailable" && asking !== "refused") {
    return (
      <Screen title={title}>
        <Alert kind="error" icon="i-offline" role="alert" title={texts("Unconfirmed")}>
          <p>{texts("Unconfirmed.Note")}</p>
        </Alert>
        <ActionBar>
          <Button look="primary" busy={asking === "asking"} onClick={() => void appSwitch.confirm()}>
            {texts("Again")}
          </Button>
        </ActionBar>
      </Screen>
    );
  }
  const failed = asking === "unavailable" || asking === "refused" ? "unavailable" : problem;
  if (failed) {
    return (
      <Titled title={title}>
        <Alert
          kind="error"
          role="alert"
          title={texts(failed === "offline" ? "Offline" : "Unavailable")}
          {...(failed === "offline" && { icon: "i-offline" })}
        >
          <p>{texts(failed === "offline" ? "Offline.Confirm" : "Unavailable.Note")}</p>
        </Alert>
        <Actions onLater={onLater}>
          <Button look="primary" onClick={problem ? ask : () => void appSwitch.confirm()}>
            {texts("Again")}
          </Button>
        </Actions>
      </Titled>
    );
  }
  const done = <Icon name="i-check" />;
  return (
    <Titled title={title}>
      <List>
        <Row title={texts("Confirm.Copy")} note={checkedText(row.kept, row.figures.sessions)} end={done} />
        {backup && <Row title={texts("Confirm.Backup")} note={moment(backup.receivedAt)} end={done} />}
      </List>
      <ul className="card facts">
        <Fact icon="i-edit" name={texts("Confirm.Now")}>
          {texts("Confirm.Now.Note")}
        </Fact>
        <Fact icon="i-lock" name={texts("Confirm.Site")}>
          {texts("Confirm.Site.Note")}
        </Fact>
        {deletionFrom && (
          <Fact icon="i-trash" name={texts("Confirm.Deletion", dayText(deletionFrom))}>
            {texts("Confirm.Deletion.Note")}
          </Fact>
        )}
      </ul>
      <p className="muted small">{texts("Confirm.Problem")}</p>
      <Actions onLater={onLater}>
        <Button
          look="primary"
          busy={asking === "asking"}
          disabled={deletionFrom === null}
          onClick={() => void appSwitch.confirm()}
        >
          {texts("Confirm.Do")}
        </Button>
      </Actions>
    </Titled>
  );
}
