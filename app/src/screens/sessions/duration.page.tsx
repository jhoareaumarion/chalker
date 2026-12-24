import { useState } from "react";
import { timeZone } from "../../clock";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { BACK, back } from "../../navigation";
import { page } from "../../page";
import { sessionLoadCounted, sessionLoadMinutes } from "../../rules/session-load";
import { sessionTypeDuration } from "../../rules/session-rules";
import { watchSource } from "../../rules/watch-texts";
import { workoutViewOf } from "../../rules/workout-view";
import { save } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { DurationPicker } from "../correct/DurationPicker";
import { correctTexts } from "../correct/words";
import { NoScreen } from "../NoScreen";
import { Edited, ownChange, type Versioned } from "./EditedPage";

const SOURCES = {
  typed: "Duration.Source.Typed",
  watch: "Duration.Source.Watch",
  run: "Duration.Source.Run",
} as const;

/** Duration.cshtml: the duration of a done session on the wheel (#906). */
function Duration({ id }: { id: string }) {
  return (
    <Edited id={id} again="Conflict.Again.Save">
      {(read) => (read.row.session.isPlanned ? <NoScreen icon="i-sessions" /> : <Typed {...read} />)}
    </Edited>
  );
}

function Typed({ data, row: { session, watch }, heading, unchanged, conflict, failed }: Versioned) {
  const counted = sessionLoadCounted(session.durationSeconds, session.durationSource, watch?.durationSeconds ?? null);
  const shown = sessionLoadMinutes(counted?.seconds ?? null);
  const [minutes, setMinutes] = useState(shown ?? 60);
  const [busy, setBusy] = useState(false);
  // The times of the workout, beside a duration that is its own.
  const times = watch && counted?.origin === "watch" ? workoutViewOf(watch, timeZone()) : null;
  const submit = async () => {
    setBusy(true);
    failed(false);
    try {
      const current = await data.find(sessions, session.id);
      if (!current || !unchanged(current)) return;
      const typed = sessionTypeDuration(current, minutes * 60, new Date().toISOString());
      if (typed) {
        ownChange(typed.updatedAt);
        await data.write(save(sessions, typed));
      }
      back();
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
        void submit();
      }}
    >
      <BackTitle
        href={BACK}
        title={correctTexts("Duration.Title")}
        source={watch && times ? watchSource(watch.provider, watch.device) : undefined}
      />
      {conflict}
      <p className="item-title">{heading}</p>
      <p className="muted small">
        {!counted
          ? correctTexts("Duration.Now.None")
          : times
            ? correctTexts(
                "Duration.Now.Watch",
                String(shown),
                correctTexts(SOURCES[counted.origin]),
                times.start,
                times.end,
              )
            : correctTexts("Duration.Now", String(shown), correctTexts(SOURCES[counted.origin]))}
      </p>
      <DurationPicker minutes={minutes} onChange={setMinutes} />
      <ActionBar>
        <Button type="submit" look="primary" icon="i-check" busy={busy}>
          {correctTexts("Duration.Save")}
        </Button>
      </ActionBar>
    </form>
  );
}

export default page("/sessions/:id/duration", Duration);
