import { useEffect, useState } from "react";
import { account, openSite } from "../../account/account";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { useData } from "../../data/useData";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import type { Erased } from "../../site-copy/check";
import { readLastCopy } from "../../site-copy/copying";
import { siteCopy } from "../../site-copy/site-copy";
import { checkText, failureText, figureLines, freshText, moment, texts } from "../../site-copy/words";
import type { SiteCopy } from "../../storage/tables";
import { useStore } from "../../store";
import { isSwitched, readSwitched } from "../../switch/after";
import { where } from "../../switch/switch";
import { Facts } from "../import/Facts";
import { ReplaceDialog } from "../import/ReplaceDialog";
import { SwitchedSite } from "./SwitchedSite";

/** The copy of the site, and how to make it again (6a to 6e of carnet-du-site-ecrans.html). */
function SiteCopyPage() {
  const copy = useData(readLastCopy);
  const row = useData(readSwitched);
  const site = useStore(where)?.site ?? null;
  const [asking, setAsking] = useState(false);
  const [checking, setChecking] = useState(false);
  const [erased, setErased] = useState<Erased | null>(null);
  useEffect(
    () => () => {
      // What it told is read; a copy that has just begun goes on.
      const { at } = siteCopy.get();
      if (at === "copied" || at === "failed") siteCopy.leave();
    },
    [],
  );

  const ask = async () => {
    // Nothing is copied from a site that is no logbook any more: this page then says so.
    if (account.get().state === "signed-in") {
      setChecking(true);
      const now = await where.ask().catch(() => null); // the copy says what is wrong
      setChecking(false);
      if (now?.state === "switched" || now?.state === "deleted") return;
    }
    setErased(await siteCopy.toErase());
    setAsking(true);
  };
  const replace = () => {
    setAsking(false);
    siteCopy.leave();
    siteCopy.accept(erased);
    open(account.get().state === "signed-in" ? "/import" : "/import/sign-in");
  };

  if (copy === undefined || row === undefined) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={texts("Copy")} />
      </div>
    );
  }
  const switchedAt = isSwitched(row, site) ? row.switchedAt : (site?.switchedAt ?? null);
  if (switchedAt !== null) {
    const from = row ?? copy;
    return (
      <SwitchedSite
        switchedAt={switchedAt}
        deletionFrom={site?.deletionFrom ?? row?.deletionFrom ?? null}
        copy={from && { copiedAt: from.copiedAt, sessions: from.figures.sessions }}
      />
    );
  }

  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Copy")} />
      {copy && (
        <>
          <News copy={copy} />
          <p>{texts("Copy.About")}</p>
          <Card gap="sm">
            <Facts
              items={[
                { term: texts("Copy.Date"), value: moment(copy.copiedAt) },
                ...figureLines(copy.figures, ["sessions", "prs", "skills"]),
                { term: texts("Copy.Check"), value: checkText(copy.differences) },
              ]}
            />
          </Card>
          <p className="muted">{texts("Copy.Before")}</p>
          <ActionBar>
            <Button onClick={() => void openSite()}>{texts("OpenSite")}</Button>
            <Button look="primary" busy={checking} onClick={() => void ask()}>
              {texts("Import")}
            </Button>
          </ActionBar>
          <ReplaceDialog
            open={asking}
            erased={erased}
            copiedAt={copy.copiedAt}
            onClose={() => setAsking(false)}
            onConfirm={replace}
          />
        </>
      )}
    </div>
  );
}

/** How the copy that was just asked for ended. One kept with a difference has said it on its own screen. */
function News({ copy }: { copy: SiteCopy }) {
  const state = useStore(siteCopy);
  const former = useStore(siteCopy.former);
  if (state.at === "copied" && former && state.copy.differences.length === 0) {
    return (
      <Alert kind="success" role="status" title={texts("Fresh")}>
        <p>{freshText(state.copy.figures, former.figures)}</p>
      </Alert>
    );
  }
  if (state.at !== "failed") return null;
  const when = moment(copy.copiedAt);
  if (state.problem === "network" && state.done === 0) {
    return (
      <Alert kind="error" role="alert" icon="i-offline" title={texts("Offline")}>
        <p>{texts("Offline.Note", when)}</p>
      </Alert>
    );
  }
  const { title, note } = failureText(state);
  return (
    <Alert
      kind="error"
      role="alert"
      title={texts("Failed")}
      {...(state.problem === "network" && { icon: "i-offline" })}
    >
      <p>
        {[`${title}.`, state.problem === "network" ? null : note, texts("Failed.Whole", when)]
          .filter(Boolean)
          .join(" ")}
      </p>
    </Alert>
  );
}

export default page("/profile/site-copy", SiteCopyPage);
