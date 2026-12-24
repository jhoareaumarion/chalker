import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { forgotten, runDraft } from "../../data/sessionDrafts";
import { BACK, openInPlace } from "../../navigation";
import { page } from "../../page";
import { remove } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { correctTexts } from "../correct/words";
import { Edited, type Versioned } from "./EditedPage";

/** Delete.cshtml: asks before a session is removed, with the PRs that came from it. */
function Delete({ id }: { id: string }) {
  return (
    <Edited id={id} again="Conflict.Again.Delete">
      {(read) => <Asked {...read} />}
    </Edited>
  );
}

function Asked({ data, row: { session }, heading, names, unchanged, conflict, failed, records }: Versioned) {
  const [busy, setBusy] = useState(false);
  const count = session.parts.length;
  const submit = async () => {
    setBusy(true);
    failed(false);
    try {
      if (!unchanged(await data.find(sessions, session.id))) return;
      // Its parts and the records that came from it go with it, and its watch workout is no longer linked.
      await data.write(remove(sessions, session.id), forgotten(session.id), forgotten(runDraft(session.id)));
      openInPlace((address) => address.startsWith(`/sessions/${session.id}`), "/sessions");
    } catch {
      failed(true);
    } finally {
      setBusy(false);
    }
  };
  return (
    <div className="stack-lg">
      <BackTitle href={BACK} title={correctTexts("Delete.Title")} />
      {conflict}
      <div className="card stack-sm">
        <p className="item-title">{heading}</p>
        <p className="muted">
          {count === 1
            ? correctTexts("Delete.Parts.One", names[0] ?? "")
            : correctTexts("Delete.Parts.Other", String(count), names.join(", "))}
        </p>
      </div>
      <Alert kind="warn">
        {count === 1 ? correctTexts("Delete.Warning.One") : correctTexts("Delete.Warning.Other", String(count))}{" "}
        {records === 0 && correctTexts("Delete.Records.None")}
        {records === 1 && correctTexts("Delete.Records.One")}
        {records > 1 && correctTexts("Delete.Records.Other", String(records))}
      </Alert>
      <ActionBar>
        <LinkButton look="ghost" href={BACK}>
          {correctTexts("Delete.Cancel")}
        </LinkButton>
        <Button look="danger-solid" icon="i-trash" busy={busy} onClick={() => void submit()}>
          {correctTexts("Delete.Submit")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/sessions/:id/delete", Delete);
