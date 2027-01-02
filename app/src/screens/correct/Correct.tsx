import { useEffect, useRef, useState } from "react";
import { catalogues } from "../../catalogues";
import { localNow, useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { EditingBand } from "../../components/EditingBand";
import type { Rpe } from "../../components/RpeChip";
import { RpeField } from "../../components/RpeField";
import { draftKeeper, forgotten, runDraft } from "../../data/sessionDrafts";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { BACK, back, focusTitle, openInPlace, useBack } from "../../navigation";
import { addedMovements } from "../../reports/reports";
import { frenchDay } from "../../rules/french";
import { partTextNames, partTextTitle } from "../../rules/part-text";
import type { Session } from "../../rules/session";
import { sessionCorrect, sessionCorrectValidates } from "../../rules/session-correct";
import { partFormViewFieldOf } from "../../rules/session-form";
import type { FormError } from "../../rules/session-input";
import { sessionLoadCounted, sessionLoadMinutes } from "../../rules/session-load";
import { sessionSummaryOf } from "../../rules/session-summary";
import {
  type StepsCorrected,
  stepsCorrectionForms,
  stepsCorrectionIsRescored,
  stepsCorrectionIsReshaped,
} from "../../rules/steps-correct";
import { stepsEntryRead } from "../../rules/steps-draft";
import {
  newStepsEntry,
  type StepsEntry,
  type StepsPlace,
  type StepsStep,
  stepsArrive,
  stepsFirstRefused,
  stepsRefusedAt,
  stepsSoleStep,
  stepsWithPart,
} from "../../rules/steps-flow";
import {
  stepsCheckScore,
  stepsCountsOf,
  stepsIsAhead,
  stepsIsScored,
  stepsIsStarted,
  stepsOnlyRests,
  stepsPartForm,
  stepsProblemOf,
  stepsWithoutEmptyBlocks,
} from "../../rules/steps-rules";
import { stepsProblemSaid, stepsTypeName } from "../../rules/steps-text";
import { remove, save as saved } from "../../storage/database";
import { newId } from "../../storage/ids";
import { ATHLETE_ID, movements as movementsTable, records, sessions } from "../../storage/tables";
import { common } from "../../texts/texts";
import { tellSaved } from "../entry/AfterSave";
import { StepLink } from "../entry/StepLink";
import { texts, words } from "../entry/source";
import { errorText, type Step, StepContext, type StepError } from "../entry/step";
import { steps } from "../entry/steps";
import { NoScreen } from "../NoScreen";
import { partWords } from "../sessions/words";
import { CorrectDuration } from "./CorrectDuration";
import { CorrectEdit } from "./CorrectEdit";
import { CorrectEvery } from "./CorrectEvery";
import { CorrectPart } from "./CorrectPart";
import { CorrectRpe } from "./CorrectRpe";
import { DurationCardView } from "./DurationCardView";
import { type CorrectionRead, readCorrection } from "./readCorrection";
import { correctTexts } from "./words";

/** The pages that a correction has beside those of the entry of a new session. */
type OwnStep = "edit" | "part" | "every" | "duration";
interface OwnPlace {
  readonly step: OwnStep;
  readonly part: number;
}
export type CorrectPlace = StepsPlace | OwnPlace;

const isOwn = (place: CorrectPlace): place is OwnPlace =>
  place.step === "edit" || place.step === "part" || place.step === "every" || place.step === "duration";

/** What the pages of the correction have beside what every step has. */
export interface Correction {
  /** What the pages of the entry read, under the id of the session. */
  readonly source: CorrectionRead["source"];
  readonly session: Session;
  readonly entry: StepsEntry;
  readonly place: CorrectPlace;
  readonly heading: string;
  readonly performed: string;
  readonly ahead: boolean;
  /** A plan that stays one: it has neither score nor RPE. */
  readonly planned: boolean;
  /** Saving it validates it. */
  readonly validating: boolean;
  /** The minutes typed on the page of the duration; null when it was not corrected. */
  readonly duration: string | null;
  /** The minutes that count, as the card says them. */
  readonly minutes: number | null;
  readonly maxes: CorrectionRead["row"]["maxes"];
  readonly error: StepError | null;
  readonly saving: boolean;
  readonly change: (change: (entry: StepsEntry) => StepsEntry) => void;
  readonly fail: (error: StepError | null) => void;
  readonly go: (to: CorrectPlace, entry?: StepsEntry) => void;
  /** « OK » and the arrow: to the page the current one was opened from. */
  readonly home: (entry?: StepsEntry) => void;
  readonly setDuration: (minutes: string) => void;
  readonly save: (entry?: StepsEntry) => void;
  readonly toScore: () => void;
}

/** The parts of the entry, each of which may come from a part of the session. */
const partsOf = (entry: StepsEntry) => entry.parts as readonly StepsCorrected[];

interface Kept {
  readonly version: string;
  readonly duration: string | null;
  readonly entry: StepsEntry;
}

function startOf({ row: { session }, parts }: CorrectionRead): StepsEntry {
  return {
    ...newStepsEntry(false),
    parts: parts ?? [],
    date: `${session.performedOn}T${session.performedAt.slice(0, 5)}`,
    rpe: session.rpe,
    notes: session.notes ?? "",
  };
}

function draftOf(content: string | null, read: CorrectionRead): Kept | null {
  if (content === null) return null;
  try {
    const kept = JSON.parse(content) as Kept;
    const entry = stepsEntryRead(JSON.stringify(kept.entry), read.source.choices, catalogues.aliases);
    return entry && { version: String(kept.version), duration: kept.duration, entry };
  } catch {
    return null;
  }
}

/** What would be saved differently: a change to it is worth keeping, and worth a question before it is left. */
const digestOf = (entry: StepsEntry, duration: string | null) =>
  JSON.stringify([
    partsOf(entry).map((part) => [part.origin?.id, stepsPartForm(part, false)]),
    entry.date,
    entry.rpe,
    entry.notes,
    duration,
  ]);

/** The correction of a session, on its own pages (ADR 0054). `parts`: opened on them, for a plan whose day has come. */
export function Correct({ id, parts }: { id: string; parts?: boolean }) {
  const read = useData(readCorrection, id);
  // The session is gone: what was typed of its correction goes with it.
  useEffect(() => {
    if (read?.gone && read.drafted) void read.gone.write(forgotten(id));
  }, [read, id]);
  if (read === undefined) return null;
  if (read.gone !== null || read.parts === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  return <Pages read={read} opensParts={parts === true} />;
}

interface Shown {
  readonly entry: StepsEntry;
  readonly place: CorrectPlace;
  readonly trail: readonly CorrectPlace[];
  readonly duration: string | null;
  readonly error: StepError | null;
  readonly visit: number;
}

const minuteNow = () => {
  const { day, time } = localNow();
  return `${day}T${time.slice(0, 5)}`;
};

/** A part that was added and left before anything was entered in it is not kept, nor a block left empty. */
function tidy(entry: StepsEntry, to: CorrectPlace): StepsEntry {
  if (to.step === "edit") {
    let { parts } = entry;
    while (parts.length > 0) {
      const last = parts.at(-1) as StepsCorrected;
      if (last.origin || stepsIsStarted(last)) break;
      parts = parts.slice(0, -1);
    }
    return { ...entry, parts: parts.map(stepsWithoutEmptyBlocks), typed: null };
  }
  if (to.step === "part") return { ...stepsWithPart(entry, to.part, stepsWithoutEmptyBlocks), typed: null };
  return entry;
}

function arrive(now: Shown, from: StepsEntry, to: CorrectPlace, trail: readonly CorrectPlace[]): Shown {
  const next = { ...now, trail, error: null, visit: now.visit + 1 };
  if (isOwn(to)) {
    const entry = tidy(from, to);
    const gone = to.step !== "edit" && to.step !== "duration" && !entry.parts[to.part];
    return { ...next, entry, place: gone ? { step: "edit", part: 0 } : to };
  }
  const entry = stepsArrive(from, to);
  return { ...next, entry, place: entry.at };
}

const isHome = ({ step }: CorrectPlace) => step === "edit" || step === "part";

/** To the last page that lists what was corrected, else to that of the session. */
function home(now: Shown, from: StepsEntry = now.entry): Shown {
  // The wheel of the duration goes back to the date and the scores, where its card is.
  if (now.place.step === "duration") return arrive(now, from, { step: "end", part: 0 }, now.trail.slice(0, -1));
  const at = now.trail.findLastIndex(isHome);
  const to = now.trail[at];
  if (to && now.place.step !== "part") return arrive(now, from, to, now.trail.slice(0, at));
  return arrive(now, from, { step: "edit", part: 0 }, []);
}

function Pages({ read, opensParts }: { read: CorrectionRead; opensParts: boolean }) {
  const { row, source, movements } = read;
  const { session } = row;
  const validating = sessionCorrectValidates(session, useToday());
  const [start] = useState(() => {
    const draft = draftOf(source.draft, read);
    const entry = draft?.entry ?? startOf(read);
    return {
      version: draft?.version ?? session.updatedAt,
      origin: digestOf(startOf(read), null),
      restored: draft !== null,
      shown: {
        entry,
        place: { step: validating && !opensParts && !draft ? "end" : "edit", part: 0 } as CorrectPlace,
        trail: [],
        duration: draft?.duration ?? null,
        error: null,
        visit: 0,
      } satisfies Shown,
    };
  });
  const [shown, setShown] = useState<Shown>(start.shown);
  const [version, setVersion] = useState(start.version);
  const [conflict, setConflict] = useState(false);
  const [saving, setSaving] = useState(false);
  const [failed, setFailed] = useState(false);
  const [asked, setAsked] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const [restored, setRestored] = useState(start.restored);
  const { entry, place, trail, duration, error, visit } = shown;
  const performed = entry.date ?? "";
  const planned = session.isPlanned && !validating;
  // Before its day a plan stays one: a date gone by is refused, and asks no score.
  const ahead = planned || (validating && stepsIsAhead(performed, minuteNow()));
  const dirty = digestOf(entry, duration) !== start.origin;

  const [keeper] = useState(() => draftKeeper(source.data, session.id, start.restored, () => setFailed(true)));
  const content = dirty
    ? JSON.stringify({ version, duration, entry: { ...entry, at: { step: "type", part: 0 } } } satisfies Kept)
    : null;
  const written = useRef(source.draft);
  useEffect(() => {
    if (written.current === content) return;
    written.current = content;
    keeper.keep(content);
  }, [content, keeper]);
  useEffect(() => {
    const flush = () => keeper.flush();
    document.addEventListener("visibilitychange", flush);
    addEventListener("pagehide", flush);
    return () => {
      flush();
      document.removeEventListener("visibilitychange", flush);
      removeEventListener("pagehide", flush);
    };
  }, [keeper]);

  const visited = useRef(0);
  useEffect(() => {
    if (visited.current === visit) return;
    visited.current = visit;
    scrollTo(0, 0);
    focusTitle();
  }, [visit]);
  useEffect(() => {
    if (!error) return;
    const page = document.querySelector("#contenu");
    page?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
    page?.querySelector(".error-msg, .alert-error")?.scrollIntoView({ block: "nearest" });
  }, [error]);

  /** The pages whose arrow leaves the correction. */
  const atRoot = place.step === "edit" || (validating && place.step === "end" && trail.length === 0);
  useBack(!leaving && (!atRoot || dirty), () => {
    if (saving) return;
    if (atRoot) return setAsked(true);
    setShown((now) => {
      if (validating && now.place.step === "rpe") return arrive(now, now.entry, { step: "end", part: 0 }, []);
      return home(now);
    });
  });
  // Once nothing takes back any more, it leaves.
  useEffect(() => {
    if (leaving) back();
  }, [leaving]);
  const leave = async () => {
    setAsked(false);
    await keeper.stop();
    await source.data.write(forgotten(session.id));
    setLeaving(true);
  };

  /** Back to the session as saved, still being corrected. */
  const discard = () => {
    setRestored(false);
    setVersion(session.updatedAt);
    setConflict(false);
    setShown((now) => ({ ...now, entry: startOf(read), duration: null, error: null }));
  };

  const go = (to: CorrectPlace, from?: StepsEntry) =>
    setShown((now) => arrive(now, from ?? now.entry, to, [...now.trail, now.place]));
  const fail = (wrong: StepError | null) => setShown((now) => ({ ...now, error: wrong }));
  const change = (changed: (entry: StepsEntry) => StepsEntry) =>
    setShown((now) => ({ ...now, entry: changed(now.entry) }));

  /** Says it on the page that holds what is wrong. */
  const show = (to: CorrectPlace, wrong: StepError) =>
    setShown((now) => ({ ...arrive(now, now.entry, to, [...now.trail, now.place]), error: wrong }));

  /** As the site checks them before it sends them: what was not touched is not asked again. */
  function partsAreWrong(): boolean {
    const parts = partsOf(entry);
    const onEdit = (message: string) => show({ step: "edit", part: 0 }, { field: "parts", message });
    if (parts.length === 0) {
      onEdit(errorText("partCountInvalid"));
      return true;
    }
    if (stepsOnlyRests(parts)) {
      onEdit(errorText("onlyRests"));
      return true;
    }
    for (const [p, part] of parts.entries()) {
      if (part.origin && !stepsCorrectionIsReshaped(part)) continue;
      const empty = part.withBuyIn && part.buyIn.length === 0;
      const problem = stepsProblemOf(part);
      if (!empty && !problem) continue;
      const sole = stepsSoleStep(part);
      const field = problem?.code === "blockRoundsInvalid" ? "rounds" : sole === "text" ? "text" : "list";
      show(sole ? { step: sole, part: p } : { step: "part", part: p }, {
        field,
        message: problem ? stepsProblemSaid(problem, words) : texts("Steps.Round.Empty"),
      });
      return true;
    }
    return false;
  }

  function scoresAreWrong(): boolean {
    if (planned || ahead) return false;
    for (const [p, part] of partsOf(entry).entries()) {
      const touched = validating || !part.origin || stepsCorrectionIsReshaped(part) || stepsCorrectionIsRescored(part);
      if (!touched || !stepsIsScored(part)) continue;
      const wrong = stepsCheckScore(part);
      if (!wrong) continue;
      const { code, line } = wrong;
      const message =
        line === null
          ? errorText(code)
          : texts("LastRound.Error", part.lines[line]?.name ?? "", String(stepsCountsOf(part)[line] ?? 0));
      const { field } = stepsRefusedAt(entry, p, code === "scoreRequired" ? "rounds" : "lr");
      show({ step: "end", part: 0 }, { field, message, line });
      return true;
    }
    return false;
  }

  async function save(given: StepsEntry = entry) {
    if (partsAreWrong() || scoresAreWrong()) return;
    // The time it is moved to has come since the page was drawn: it is not to come any more, and its score is asked.
    if (validating && ahead && !stepsIsAhead(performed, minuteNow())) {
      return setShown((now) => arrive(now, given, { step: "end", part: 0 }, now.trail));
    }
    setSaving(true);
    setFailed(false);
    try {
      const { data } = source;
      const current = await data.find(sessions, session.id);
      // The page says that it is gone.
      if (!current) return;
      if (current.updatedAt !== version) {
        setVersion(current.updatedAt);
        setConflict(true);
        scrollTo(0, 0);
        return;
      }
      const [all, athlete, held] = [await allMovements(data), await theAthlete(data), await allRecords(data)];
      const { forms, kept } = stepsCorrectionForms(partsOf(given), current, all, ahead, validating);
      const { recorded, errors } = sessionCorrect(
        current,
        { performed, notes: given.notes, rpe: given.rpe, parts: forms, kept, durationMinutes: duration },
        {
          movements: all,
          catalogue: catalogues.movements,
          benchmarks: catalogues.benchmarks,
          athlete,
          athleteId: ATHLETE_ID,
          records: held,
        },
        new Date().toISOString(),
        `${minuteNow()}:00`,
        newId,
      );
      if (!recorded) return refuse(errors);
      await keeper.stop();
      await data.write(
        ...recorded.movements.map((movement) => saved(movementsTable, movement)),
        saved(sessions, recorded.session),
        ...recorded.removed.map(({ id }) => remove(records, id)),
        ...recorded.added.map((record) => saved(records, record)),
        forgotten(session.id),
        // Validated by hand: there is nothing left to run. A plan that stays one says that it has changed.
        ...(recorded.session.isPlanned ? [] : [forgotten(runDraft(session.id))]),
      );
      addedMovements.ask(recorded.movements);
      tellSaved(recorded.session, recorded.added);
      openInPlace((address) => address.startsWith(`/sessions/${session.id}`), `/sessions/${session.id}`);
    } catch {
      // Nothing was written: the correction is still there, and its draft too.
      setFailed(true);
    } finally {
      setSaving(false);
    }
  }

  /** What the rules of the session refuse, said on the page that holds it. */
  function refuse(errors: readonly FormError[]) {
    const places = errors.map((each) => ({
      ...stepsRefusedAt(entry, each.part, each.part === null ? fieldOf(each) : partFormViewFieldOf(each)),
      code: each.code,
      part: each.part,
    }));
    const first = stepsFirstRefused(places);
    const found = places.find((each) => each === first);
    if (!first || !found) return;
    const today = frenchDay(localNow().day, "d MMMM yyyy");
    const { code, part } = found;
    const message = code === "dateInFuture" || code === "dateInPast" ? errorText(code, today) : errorText(code);
    const { step } = first.at;
    const to: CorrectPlace =
      step === "summary" || step === "parts"
        ? { step: "edit", part: 0 }
        : step === "round" || step === "lift" || step === "buyIn"
          ? { step: "part", part: part ?? 0 }
          : first.at;
    show(to, { field: first.field, message });
  }

  const current = session.updatedAt !== version || conflict;
  const heading = partTextNames(partWords, session.plannedSkills, lifts(), session.parts, (part) =>
    partTextTitle(partWords, part),
  ).join(" + ");
  function lifts() {
    return session.plannedLifts.flatMap((id) => movements.get(id)?.name ?? []);
  }

  const watchSeconds = row.watch?.durationSeconds ?? null;
  const counted =
    duration === null
      ? sessionLoadCounted(session.durationSeconds, session.durationSource, watchSeconds)
      : { seconds: Number(duration) * 60, origin: "typed" as const };
  const minutes = sessionLoadMinutes(counted?.seconds ?? null);

  const correction: Correction = {
    session,
    source,
    entry,
    place,
    heading,
    performed,
    ahead,
    planned,
    validating,
    duration,
    minutes,
    maxes: row.maxes,
    error,
    saving,
    change,
    fail,
    go,
    home: (from) => setShown((now) => home(now, from)),
    setDuration: (typed) => setShown((now) => home({ ...now, duration: typed })),
    save: (given) => void save(given),
    toScore: () => {
      if (!partsAreWrong()) go({ step: "end", part: 0 });
    },
  };

  const step: Step = {
    entry: { ...entry, at: isOwn(place) ? entry.at : place },
    at: isOwn(place) ? entry.at : place,
    source,
    ahead,
    performed,
    error,
    saving,
    change,
    fail,
    go: (to, from) => {
      // The page of a new part takes the place of the choice of its type, so that « OK » and the arrow come back to it.
      // The lines of a lift are listed on the page of its part: one just chosen is given its sets at once.
      if (to.step === "lift") {
        const given = from ?? entry;
        const sets = given.parts[to.part]?.blocks[to.block ?? 0]?.lines.length ?? 0;
        if (sets > 0) return setShown((now) => home(now, given));
        return setShown((now) => arrive(now, given, { ...to, step: "series" }, now.trail));
      }
      if (place.step !== "type") return go(to, from);
      setShown((now) => {
        const added = from ?? now.entry;
        const sole = stepsSoleStep(added.parts[to.part]);
        const own: CorrectPlace = sole ? { step: sole, part: to.part } : { step: "part", part: to.part };
        const chosen = arrive(now, added, own, now.trail);
        if (sole || added.parts[to.part]?.type === "accessory") return chosen;
        return arrive(chosen, chosen.entry, { step: "time", part: to.part }, [...now.trail, own]);
      });
    },
    next: (from) => {
      // Moved to later, the plan stays one: there is no RPE to give.
      if (validating && place.step === "end") {
        if (ahead) return void save(from);
        return go({ step: "rpe", part: 0 }, from);
      }
      setShown((now) => home(now, from));
    },
    restart: (from) => setShown((now) => arrive(now, from, { step: "edit", part: 0 }, [])),
    save: () => void save(),
    eyebrow: eyebrowOf(entry, place, validating, ahead),
    end: {
      title: (dateOnly) => {
        if (validating) return texts(dateOnly ? "Steps.End.Title.Ahead" : "Steps.End.Title");
        if (planned) return correctTexts("Steps.Summary.Date");
        const durations = !session.isPlanned;
        if (dateOnly) return correctTexts(durations ? "Edit.Results.Duration.NoScore" : "Edit.Results.NoScore");
        return correctTexts(durations ? "Edit.Results.Duration" : "Edit.Results");
      },
      hint: session.isPlanned,
      submit: validating ? (ahead ? correctTexts("Edit.Save") : texts("Steps.Continue")) : correctTexts("Edit.Ok"),
      after: validating ? (
        <p>
          <StepLink className="text-link" onOpen={() => go({ step: "edit", part: 0 })}>
            {correctTexts("Validate.Parts")}
          </StepLink>
        </p>
      ) : (
        !planned && (
          <>
            <RpeField
              optional
              {...(session.rpe !== null && { clearable: true })}
              value={entry.rpe as Rpe | null}
              onChange={(rpe) => change((now) => ({ ...now, rpe }))}
            />
            <DurationCardView
              card={{ counted, watchSeconds: null }}
              onChange={() => go({ step: "duration", part: 0 })}
            />
          </>
        )
      ),
    },
  };

  const Shared = isOwn(place) ? null : steps[place.step as StepsStep];
  const own =
    place.step === "edit" ? (
      <CorrectEdit correction={correction} />
    ) : place.step === "part" ? (
      <CorrectPart correction={correction} />
    ) : place.step === "every" ? (
      <CorrectEvery correction={correction} />
    ) : place.step === "duration" ? (
      <CorrectDuration correction={correction} />
    ) : validating && place.step === "rpe" ? (
      <CorrectRpe correction={correction} />
    ) : (
      Shared && <Shared />
    );
  return (
    <div className="stack">
      {!(validating && (place.step === "end" || place.step === "rpe")) && (
        <EditingBand {...(place.step === "edit" && { onCancel: () => (dirty ? setAsked(true) : setLeaving(true)) })} />
      )}
      {restored && visit === 0 && (
        <Alert
          role="status"
          action={
            <Button small onClick={discard}>
              {texts("Draft.Discard")}
            </Button>
          }
        >
          {texts("Draft.Restored")}
        </Alert>
      )}
      {current && (
        <Alert kind="warn" role="alert">
          {correctTexts(
            "Conflict.Saved",
            sessionSummaryOf(session, movements, correctTexts("Date.WithWeekday"), partWords),
          )}{" "}
          {correctTexts("Conflict.Again.Save")}
        </Alert>
      )}
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      <StepContext value={step}>
        <div className="stack" key={visit}>
          {own}
        </div>
      </StepContext>
      <ConfirmDialog
        open={asked}
        onClose={() => setAsked(false)}
        title={correctTexts("Edit.Leave")}
        confirm={{ text: correctTexts("Edit.Ok"), look: "danger-solid", onClick: () => void leave() }}
      >
        {null}
      </ConfirmDialog>
    </div>
  );
}

/** `eyebrow` of steps-edit.js. */
function eyebrowOf(entry: StepsEntry, { step, part: p }: CorrectPlace, validating: boolean, ahead: boolean): string {
  if (step === "end" || step === "duration") {
    if (!validating) return correctTexts("Edit.Title");
    return correctTexts(ahead ? "Validate.Title" : "Validate.Eyebrow.Score");
  }
  const number = correctTexts("Part", String(p + 1));
  const part = entry.parts[p];
  if (step === "part" && part?.attempt) {
    return [number, correctTexts("Benchmark.Eyebrow"), stepsTypeName(part.type, words)].join(" · ");
  }
  if (step === "part" || !part) return number;
  return [number, stepsTypeName(part.type, words)].join(" · ");
}

/** `FieldOf` of SessionFormModel.cs, for an error of the session itself. */
const fieldOf = ({ code }: FormError) =>
  code === "partCountInvalid" || code === "onlyRests" ? "add-h" : code.startsWith("date") ? "date" : "notes";
