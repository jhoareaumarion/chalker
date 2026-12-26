import { backing } from "../../backup/automatically";
import { texts as backupTexts, rowNote } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { connections } from "../../connections/connections";
import { logbookBegun } from "../../logbook";
import { useBack } from "../../navigation";
import { BRANDS } from "../../readings/automatic";
import { moment } from "../../site-copy/words";
import type { SiteSwitch } from "../../storage/tables";
import { useStore } from "../../store";
import type { Site } from "../../switch/site";
import { where } from "../../switch/switch";
import type { Passage as Passed } from "../../switch/switching";
import { dayOf, dayText, texts } from "../../switch/words";
import { brandWords } from "../apps/words";
import { Screen } from "../import/CopyScreens";
import { Titled } from "./parts";

/** Coming back after an interruption: what is done stays done (8). */
export function Passage({ passage: { row, backup, next }, onContinue }: { passage: Passed; onContinue: () => void }) {
  const { on } = useStore(backing);
  const done = <Icon name="i-check" />;
  const kept = backup !== null || next === "ask";
  return (
    <Titled title={texts("Passage")}>
      <List>
        <Row title={texts("Confirm.Copy")} note={moment(row.copiedAt)} end={done} />
        {on ? (
          <Row title={texts("Passage.Key")} end={done} />
        ) : (
          <Row title={texts("Passage.Key.ToDo")} note={texts("Passage.ToDo")} />
        )}
        {kept ? (
          <Row
            title={texts("Confirm.Backup")}
            note={moment(backup?.receivedAt ?? row.backupReceivedAt ?? row.copiedAt)}
            end={done}
          />
        ) : (
          <Row title={texts("Passage.Backup")} note={texts("Passage.ToDo")} />
        )}
        <Row title={texts("Passage.Switch")} note={texts("Passage.ToConfirm")} />
      </List>
      {next !== "ask" && (
        <Alert title={texts("Passage.Meanwhile")}>
          <p>{texts("Passage.Meanwhile.Note")}</p>
        </Alert>
      )}
      <ActionBar>
        <Button look="primary" onClick={onContinue}>
          {texts("Continue")}
        </Button>
      </ActionBar>
    </Titled>
  );
}

/** The app is the logbook (9). */
export function Done({ row, onLeave }: { row: SiteSwitch; onLeave: () => void }) {
  const states = useStore(connections);
  const backups = useStore(backing);
  const onSite = useStore(where)?.site.connectedApps ?? [];
  const again = BRANDS.filter((brand) => onSite.includes(brand) && states?.[brand] === "none");
  const go = (...pages: string[]) => {
    onLeave();
    logbookBegun(...pages);
  };
  useBack(true, () => go());
  return (
    <Screen title={texts("Done")}>
      <Alert kind="success" role="status" title={texts("Done.Title")}>
        <p>{texts("Done.Note")}</p>
      </Alert>
      <List>
        {again.map((brand) => (
          <Row
            key={brand}
            title={brandWords[brand].name}
            note={texts(`Done.${brand}`)}
            onClick={() => go("/profile", `/profile/apps/${brand}/connect`)}
          />
        ))}
        {row.deletionFrom && <Row title={texts("Done.Site")} note={texts("Readable", dayText(row.deletionFrom))} />}
        <Row title={backupTexts("Backups")} note={rowNote(backups).note} />
      </List>
      <p className="muted small">{texts("Done.Icon")}</p>
      <ActionBar>
        <Button look="ghost" onClick={() => go()}>
          {texts("Home")}
        </Button>
        <Button look="primary" icon="i-plus" onClick={() => go("/sessions/choose")}>
          {texts("NewSession")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

export interface ElsewhereProps {
  site: Site;
  onBack: () => void;
  onRestore: () => void;
  /** The logbook as the site has it, without a key. */
  onSite: () => void;
  /** Whether a logbook is noted in on this phone. */
  inUse: boolean;
  /** Null where there is a logbook already. */
  onNew: (() => void) | null;
}

/** The switch was made on another phone: the site is older than the backups (11 and 11a). */
export function Elsewhere({ site, onBack, onRestore, onSite, inUse, onNew }: ElsewhereProps) {
  useBack(true, onBack);
  const isDeleted = site.state === "deleted";
  const since = site.switchedAt === null ? "" : dayOf(site.switchedAt);
  return (
    <Titled title={texts(isDeleted ? "Elsewhere.Deleted" : "Elsewhere")}>
      <p>
        {isDeleted
          ? texts("Elsewhere.Deleted.Note", dayOf(site.deletedAt ?? site.switchedAt ?? ""))
          : texts("Elsewhere.Note", since)}
      </p>
      {inUse && <p>{texts("Elsewhere.Here")}</p>}
      {!isDeleted && (
        <List>
          <Row title={texts("Elsewhere.NoKey")} note={texts("Elsewhere.NoKey.Note", since)} onClick={onSite} />
        </List>
      )}
      <ActionBar>
        <Button look="ghost" onClick={isDeleted && onNew ? onNew : onBack}>
          {texts(isDeleted && onNew ? "Elsewhere.New" : "Back")}
        </Button>
        <Button look="primary" onClick={onRestore}>
          {texts("Restore")}
        </Button>
      </ActionBar>
    </Titled>
  );
}

/** The account has nothing on the site (16c). */
export function Empty(props: { name: string; onBack: () => void; onAnother: () => void; onNew: (() => void) | null }) {
  const { name, onBack, onAnother, onNew } = props;
  useBack(true, onBack);
  return (
    <Screen title={texts("Empty")}>
      <p>{texts("Empty.Note", name)}</p>
      <p>{texts("Empty.Other")}</p>
      <ActionBar>
        {!onNew && (
          <Button look="ghost" onClick={onBack}>
            {texts("Back")}
          </Button>
        )}
        <Button look={onNew ? "ghost" : "primary"} onClick={onAnother}>
          {texts("OtherAccount")}
        </Button>
        {onNew && (
          <Button look="primary" onClick={onNew}>
            {texts("Elsewhere.New")}
          </Button>
        )}
      </ActionBar>
    </Screen>
  );
}
