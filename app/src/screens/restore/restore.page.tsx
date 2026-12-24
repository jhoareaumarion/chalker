import { useCallback, useEffect, useRef, useState } from "react";
import { account } from "../../account/account";
import { type Unfinished, useSignIn } from "../../account/useSignIn";
import { backing } from "../../backup/automatically";
import { KEPT } from "../../backup/backup";
import { phone, type RestorableBackup } from "../../backup/phone";
import type { RecoveryKey } from "../../backup/recovery-key";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { chooseBackupFile } from "../../files/files";
import { logbookFile } from "../../files/phone";
import { chosenFile, type FileProblem } from "../../files/source";
import { logbook, START } from "../../logbook";
import { BACK, close, focusTitle, restart, useBack } from "../../navigation";
import { page } from "../../page";
import { fromTheHomelab, restore } from "../../restore/restore";
import type { Picked } from "../../restore/restoring";
import { texts } from "../../restore/words";
import { moment } from "../../site-copy/words";
import { useStore } from "../../store";
import { SignInProblem } from "../backup/SignInProblem";
import { keepArrival, readArrival } from "../start/draft";
import { FileRefused } from "./FileRefused";
import { Key } from "./Key";
import { Failed, ReplaceQuestion, Restored, Running } from "./Outcomes";

type Step =
  | { readonly step: "start"; readonly problem: "offline" | "unavailable" | null }
  /** `all` is null until the homelab has answered. */
  | { readonly step: "list"; readonly all: readonly RestorableBackup[] | null }
  | { readonly step: "key" }
  | { readonly step: "lost" }
  /** A file was chosen: whether this phone has a key is being asked. */
  | { readonly step: "file" };

/** A backup of the homelab, from the sign-in to the logbook in place (5 to 6c of sauvegarde-ecrans.html). */
function Restore() {
  const state = useStore(restore);
  const who = useStore(account);
  const name = who.state === "signed-in" ? who.name : "";
  /** The file that was chosen in Profil, where back and « Annuler » lead then. */
  const [fromProfile] = useState(chosenFile.get);
  const [now, setNow] = useState<Step>(fromProfile ? { step: "file" } : { step: "start", problem: null });
  const [listed, setListed] = useState<readonly RestorableBackup[]>([]);
  const [picked, setPicked] = useState<Picked | null>(null);
  const [refused, setRefused] = useState<FileProblem | null>(null);
  /** Where a file that is not restored leaves the athlete: where they chose it. */
  const before = useRef<Step>({ step: "start", problem: null });
  const [typed, setTyped] = useState("");
  /** The key that the last try was made with. */
  const lastKey = useRef<RecoveryKey | typeof KEPT>(KEPT);

  const list = useCallback(async () => {
    setNow({ step: "list", all: null });
    try {
      const { backups } = await phone.restorable();
      setListed(backups);
      setNow({ step: "list", all: backups });
    } catch (error) {
      const code = (error as { code?: string }).code;
      // Not in the group, or without a logbook on the site: this account has none.
      if (code === "refused") setNow({ step: "list", all: [] });
      else if (code === "signed-out") setNow({ step: "start", problem: null });
      else setNow({ step: "start", problem: code === "offline" ? "offline" : "unavailable" });
    }
  }, []);
  const signIn = useSignIn(() => void list());

  const start = useCallback((from: Picked, key: RecoveryKey | typeof KEPT) => {
    lastKey.current = key;
    void restore.start(from, key);
  }, []);
  /** A phone with a key tries it first, without showing it. */
  const openFile = useCallback(
    async (from: Picked) => {
      setPicked(from);
      setTyped("");
      const key = await logbookFile.key().catch(() => null);
      setNow({ step: "key" });
      if (key?.kept) start(from, KEPT);
    },
    [start],
  );
  useEffect(() => {
    chosenFile.set(null);
    // One that ended while this page was not on screen is told now.
    if (restore.get().at === "restored") return restore.leave;
    restore.leave();
    if (fromProfile) void openFile(fromProfile);
    else if (account.get().state === "signed-in") void list();
    return restore.leave;
  }, [list, openFile, fromProfile]);

  const view = state.at === "none" || state.at === "question" ? now.step : state.at;
  const waits = now.step === "list" && now.all === null;
  // biome-ignore lint/correctness/useExhaustiveDependencies: each view has its title.
  useEffect(() => {
    scrollTo(0, 0);
    focusTitle();
  }, [view, waits]);

  const toTheList = () => {
    restore.leave();
    void list();
  };
  const chooseAFile = async () => {
    setRefused(null);
    const chosen = await chooseBackupFile();
    if (chosen === null) return;
    restore.leave();
    if (typeof chosen === "string") {
      setNow(before.current);
      return setRefused(chosen);
    }
    if (now.step === "start" || now.step === "list") before.current = now;
    await openFile(chosen);
  };
  const choose = (one: RestorableBackup) => {
    const from = fromTheHomelab(one, listed[0] ?? one, name);
    setPicked(from);
    // The phone that made them has the key.
    if (backing.get().on) start(from, KEPT);
    else setNow({ step: "key" });
  };
  const toTheKeyless = () => {
    restore.leave();
    setNow({ step: "lost" });
  };

  const file = picked?.local === true;
  const backToTheList = () => {
    setTyped("");
    restore.leave();
    if (!file) setNow({ step: "list", all: listed });
    else if (fromProfile) close();
    else setNow(before.current);
  };

  const typing = now.step === "key" || state.at === "key";
  // From Profil, back leaves the page from the key that is asked first.
  const stays = now.step === "lost" || (now.step === "key" && !fromProfile);
  useBack(state.at === "none" ? stays : state.at === "key", () => {
    if (now.step === "lost") setNow({ step: "key" });
    else backToTheList();
  });

  switch (state.at) {
    case "running":
      return <Running step={state.step} file={file} />;
    case "restored":
      return <Restored {...state} receivedAt={picked?.receivedAt ?? null} />;
    case "failed":
      return (
        <Failed
          problem={state.problem}
          file={file}
          onAgain={() => picked && start(picked, lastKey.current)}
          onOther={file ? () => void chooseAFile() : toTheList}
          onLater={() => {
            restore.leave();
            close();
          }}
        />
      );
  }
  if (now.step === "file") return null;
  // The question comes over the list, where « Annuler » leads.
  const asks = state.at === "question";
  if (typing && now.step !== "lost" && !asks) {
    return (
      <Key
        of={picked?.receivedAt ? texts("Key.Of", moment(picked.receivedAt)) : ""}
        typed={typed}
        onTyped={setTyped}
        wrong={state.at === "key" && state.wrong}
        other={state.at === "key" && !state.wrong}
        onKey={(key) => picked && start(picked, key)}
        onLost={toTheKeyless}
      />
    );
  }
  const { unfinished } = signIn;
  // Another account was tried from an empty list, and why it is not signed in is said at the start.
  const toTheStart = now.step === "list" && now.all?.length === 0 && unfinished !== null && unfinished.end !== "left";
  return (
    <>
      {now.step === "lost" && !asks && <Lost />}
      {((asks && !file) || (now.step === "list" && !toTheStart)) && (
        <Choose
          all={now.step === "list" ? now.all : listed}
          name={name}
          refused={refused}
          onFile={() => void chooseAFile()}
          onChoose={choose}
          onAnother={() => void signIn.start(true)}
        />
      )}
      {(now.step === "start" || toTheStart) && (
        <Start
          problem={now.step === "start" ? now.problem : null}
          unfinished={unfinished}
          busy={signIn.busy}
          refused={refused}
          onFile={() => void chooseAFile()}
          onSignIn={(another) => {
            if (!another && account.get().state === "signed-in") void list();
            else void signIn.start(another);
          }}
        />
      )}
      {asks && file && <h1>{texts("Title")}</h1>}
      {asks && <ReplaceQuestion {...state} onClose={backToTheList} />}
    </>
  );
}

interface StartProps {
  problem: "offline" | "unavailable" | null;
  unfinished: Unfinished | null;
  busy: boolean;
  onSignIn: (another: boolean) => void;
  refused: FileProblem | null;
  onFile: () => void;
}

/** The way without an account: a file that the athlete kept, here and in Choose when there is no backup. */
const FromAFile = ({ note, onFile }: { note: string; onFile: () => void }) => (
  <List flat>
    <Row start={<Icon name="i-down" />} title={texts("File")} note={note} onClick={onFile} />
  </List>
);

function Start({ problem, unfinished, busy, onSignIn, refused: fileRefused, onFile }: StartProps) {
  const refused = unfinished?.end === "refused";
  const again = problem || unfinished?.end === "offline" || unfinished?.end === "unavailable";
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Title")} />
        <p>{texts("Needs")}</p>
      </div>
      {unfinished && <SignInProblem end={unfinished} refused="Refused.Restore" />}
      {!unfinished && problem === "offline" && (
        <Alert kind="error" icon="i-offline" role="alert" title={texts("Offline")}>
          <p>{texts("Offline.Note")}</p>
        </Alert>
      )}
      {!unfinished && problem === "unavailable" && (
        <Alert kind="error" role="alert" title={texts("Unavailable")}>
          <p>{texts("Unavailable.Note")}</p>
        </Alert>
      )}
      {fileRefused && <FileRefused problem={fileRefused} />}
      <p className="muted">{[texts("NoKey"), !logbook.get() && texts("NoKey.New")].filter(Boolean).join(" ")}</p>
      <FromAFile note={texts("File.Start")} onFile={onFile} />
      <ActionBar>
        <Button look="primary" busy={busy} onClick={() => onSignIn(refused)}>
          {texts(refused ? "Another" : again ? "Again" : "SignIn")}
        </Button>
      </ActionBar>
    </div>
  );
}

interface ChooseProps {
  all: readonly RestorableBackup[] | null;
  name: string;
  onChoose: (one: RestorableBackup) => void;
  onAnother: () => void;
  refused: FileProblem | null;
  onFile: () => void;
}

function Choose({ all, name, onChoose, onAnother, refused, onFile }: ChooseProps) {
  if (all?.length === 0) {
    return (
      <div className="stack">
        <div className="stack-sm">
          <h1>{texts("Empty")}</h1>
          <p>{texts("Empty.Note", name)}</p>
        </div>
        <p>{texts("Empty.Other")}</p>
        {refused && <FileRefused problem={refused} />}
        <FromAFile note={texts("File.Empty")} onFile={onFile} />
        <ActionBar>
          <Button look="ghost" onClick={close}>
            {texts("Back")}
          </Button>
          <Button look="primary" onClick={onAnother}>
            {texts("Another")}
          </Button>
        </ActionBar>
      </div>
    );
  }
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Choose")} />
      <p className="muted small">{name}</p>
      <List>
        {all === null && <Row busy title={texts("Choose.Wait")} />}
        {all?.map((one, at) => (
          <Row
            key={one.id}
            title={moment(one.receivedAt)}
            note={at === 0 && texts("Choose.Latest")}
            onClick={() => onChoose(one)}
          />
        ))}
      </List>
    </div>
  );
}

/** « Je n’ai plus ma clé » (5g). Someone who has a logbook here is not told to begin another one. */
function Lost() {
  const anew = () => {
    keepArrival({ ...readArrival(), screen: "level" });
    restart(START);
  };
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Key.Lost")} />
      <Alert kind="warn" icon="i-lock" title={texts("Lost")}>
        <p>{texts("Lost.Note")}</p>
      </Alert>
      <Card gap="sm">
        <p className="label">{texts("Lost.Phone")}</p>
        <p>{texts("Lost.Phone.Note")}</p>
      </Card>
      {!logbook.get() && (
        <>
          <List flat>
            <Row
              href="#/import/sign-in"
              start={<Icon name="i-sessions" />}
              title={texts("Lost.Site")}
              note={texts("Lost.Site.Note")}
            />
          </List>
          <ActionBar>
            <Button look="primary" onClick={anew}>
              {texts("Lost.New")}
            </Button>
          </ActionBar>
        </>
      )}
    </div>
  );
}

export default page("/restore", Restore, { alone: true });
