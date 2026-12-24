import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import type { Rpe } from "../../components/RpeChip";
import { RpeField } from "../../components/RpeField";
import { BACK, open, openInPlace } from "../../navigation";
import { page } from "../../page";
import { durationCardNamesWatch } from "../../rules/duration-card";
import { sessionLoadCounted } from "../../rules/session-load";
import { sessionDropTypedDuration, sessionRate } from "../../rules/session-rules";
import { watchSource } from "../../rules/watch-texts";
import { save } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { DurationCardView } from "../correct/DurationCardView";
import { correctTexts } from "../correct/words";
import { NoScreen } from "../NoScreen";
import { Edited, type Versioned } from "./EditedPage";

/** Rate.cshtml, « Noter l'effort »: the rating of a done session and its duration. */
function Rate({ id }: { id: string }) {
  return (
    <Edited id={id} again="Conflict.Again.Save">
      {(read) => (read.row.session.isPlanned ? <NoScreen icon="i-sessions" /> : <Rated {...read} />)}
    </Edited>
  );
}

function Rated({ data, row: { session, watch }, heading, unchanged, conflict, failed }: Versioned) {
  const [rpe, setRpe] = useState(session.rpe);
  const [busy, setBusy] = useState(false);
  const watchSeconds = watch?.durationSeconds ?? null;
  const card = {
    counted: sessionLoadCounted(session.durationSeconds, session.durationSource, watchSeconds),
    watchSeconds,
  };
  /** `fromWatch`: the watch's duration is taken, which drops the one typed (#906). */
  const submit = async (fromWatch: boolean) => {
    setBusy(true);
    failed(false);
    try {
      const current = await data.find(sessions, session.id);
      if (!current || !unchanged(current)) return;
      const now = new Date().toISOString();
      const rated = sessionRate(current, rpe, now);
      const saved = (fromWatch ? sessionDropTypedDuration(rated, now) : null) ?? rated;
      await data.write(save(sessions, saved));
      openInPlace((address) => address.startsWith(`/sessions/${session.id}`), `/sessions/${session.id}`);
    } catch {
      failed(true);
    } finally {
      setBusy(false);
    }
  };
  return (
    <form
      className="stack-lg"
      onSubmit={(event) => {
        event.preventDefault();
        void submit(false);
      }}
    >
      <BackTitle
        href={BACK}
        title={correctTexts("Rpe.Title")}
        source={watch && durationCardNamesWatch(card) ? watchSource(watch.provider, watch.device) : undefined}
      />
      {conflict}
      <p className="item-title">{heading}</p>
      <RpeField value={rpe as Rpe | null} onChange={setRpe} {...(session.rpe !== null && { clearable: true })} />
      <DurationCardView
        card={card}
        onTake={() => void submit(true)}
        onChange={() => open(`/sessions/${session.id}/duration`)}
      />
      <ActionBar>
        <Button type="submit" look="primary" busy={busy}>
          {correctTexts("Rpe.Save")}
        </Button>
      </ActionBar>
    </form>
  );
}

export default page("/sessions/:id/rpe", Rate);
