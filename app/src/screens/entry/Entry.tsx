import { useEffect, useRef, useState } from "react";
import { catalogues } from "../../catalogues";
import { localNow, useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { draftKeeper, forgotten, NEW_SESSION } from "../../data/sessionDrafts";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { focusTitle, openInPlace, useBack } from "../../navigation";
import { addedMovements } from "../../reports/reports";
import { areaOfClass, isOpenGym } from "../../rules/bookings";
import { frenchDay } from "../../rules/french";
import { newSessionRecord } from "../../rules/new-session";
import { partFormViewFieldOf } from "../../rules/session-form";
import type { FormError } from "../../rules/session-input";
import { stepsEntryRead } from "../../rules/steps-draft";
import {
  type StepsEntry,
  type StepsPlace,
  stepsArrive,
  stepsBefore,
  stepsEntryIsChanged,
  stepsEntryIsPast,
  stepsEntryIsSame,
  stepsEntryIsStarted,
  stepsFirstRefused,
  stepsForClass,
  stepsIsAtClass,
  stepsNext,
  stepsRefusedAt,
} from "../../rules/steps-flow";
import { stepsIsAhead, stepsPartForms } from "../../rules/steps-rules";
import { remove, save as saved } from "../../storage/database";
import { newId } from "../../storage/ids";
import { ATHLETE_ID, movements, records, sessions } from "../../storage/tables";
import { isTab } from "../../tabs";
import { common } from "../../texts/texts";
import { preparing } from "../bookings/preparing";
import { tellSaved } from "./AfterSave";
import { type EntrySource, readEntry, texts } from "./source";
import { errorText, type Step, StepContext, type StepError } from "./step";
import { steps } from "./steps";
import { Waiting } from "./Waiting";

/** Now, to the minute: "2026-12-24T18:30". */
const minuteNow = () => {
  const { day, time } = localNow();
  return `${day}T${time.slice(0, 5)}`;
};

/** A new session, one question at a time. `asked` is what it begins with when no draft waits. */
export function Entry({ asked: given }: { asked: StepsEntry }) {
  const source = useData(readEntry);
  // The class that « Préparer » was pressed on, as it was then.
  const [asked] = useState(() => {
    const booked = preparing();
    if (!booked) return given;
    const ahead = given.proposal !== null || stepsIsAhead(`${booked.day}T${booked.startsAt.slice(0, 5)}`, minuteNow());
    return stepsForClass(given, booked, ahead);
  });
  return source && <Drafted asked={asked} source={source} />;
}

/** The draft goes on where it was left; one of another kind of entry is never dropped without a tap. */
function Drafted({ asked, source }: { asked: StepsEntry; source: EntrySource }) {
  const [draft, setDraft] = useState(() => {
    const read = source.draft === null ? null : stepsEntryRead(source.draft, source.choices, catalogues.aliases);
    return read && stepsEntryIsPast(read, localNow().day) ? null : read;
  });
  // One that is not taken up is still there, until another takes its place.
  const [there, setThere] = useState(source.draft !== null);
  const [taken, setTaken] = useState(false);
  // The button that was pressed is gone with what it was about.
  const answered = useRef(false);
  useEffect(() => {
    if (!answered.current) return;
    answered.current = false;
    focusTitle();
  });
  const erase = async () => {
    await source.data.write(forgotten(NEW_SESSION));
    answered.current = true;
    setThere(false);
    setDraft(null);
  };
  if (draft && !stepsEntryIsSame(draft, asked) && !taken) {
    return (
      <Waiting
        asked={asked}
        draft={draft}
        onTakeUp={() => {
          answered.current = true;
          setTaken(true);
        }}
        onErase={erase}
      />
    );
  }
  return (
    <Pages
      key={draft ? "draft" : "new"}
      start={draft ?? asked}
      asked={asked}
      source={source}
      exists={there}
      onErase={draft && !taken ? erase : null}
    />
  );
}

interface Shown {
  readonly entry: StepsEntry;
  /** The pages gone through, that back returns to. */
  readonly trail: readonly StepsPlace[];
  readonly error: StepError | null;
  /** Grows with each page shown. */
  readonly visit: number;
}

interface PagesProps {
  start: StepsEntry;
  /** What was asked for, before anything was entered. */
  asked: StepsEntry;
  source: EntrySource;
  /** A draft is there already. */
  exists: boolean;
  /** Takes the draft away, when the page says that it was taken up again. */
  onErase: (() => void) | null;
}

function Pages({ start, asked, source, exists, onErase }: PagesProps) {
  const [shown, setShown] = useState<Shown>({ entry: start, trail: [], error: null, visit: 0 });
  const [opened] = useState(minuteNow);
  const [saving, setSaving] = useState(false);
  /** Before the button is drawn as pressed: a second press would make a second session. */
  const pressed = useRef(false);
  const [failed, setFailed] = useState(false);
  const { entry, trail, error, visit } = shown;
  const performed = entry.date ?? opened;
  useToday(); // drawn again at midnight, which makes the plan of a day the session of that day
  const { proposal } = entry;
  const ahead = proposal !== null || stepsIsAhead(performed, minuteNow());

  const [keeper] = useState(() => draftKeeper(source.data, NEW_SESSION, exists, () => setFailed(true)));
  const kept = useRef(start);
  useEffect(() => {
    if (kept.current === entry) return;
    kept.current = entry;
    const worth = entry.proposal ? stepsEntryIsChanged(entry, asked) : stepsEntryIsStarted(entry);
    keeper.keep(worth ? JSON.stringify(entry) : null);
  }, [entry, asked, keeper]);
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

  // The frame does it for the page of the app, here for each question.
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

  const arrive = (now: Shown, from: StepsEntry, to: StepsPlace, left: readonly StepsPlace[]): Shown => {
    const arrived = stepsArrive(from, to);
    // Back leaves an entry from the summary that it opened on, whatever was changed from there.
    const home = arrived.onSummary && arrived.at.step === "summary";
    return { entry: arrived, trail: home ? [] : left, error: null, visit: now.visit + 1 };
  };
  const goBack = (now: Shown, from: StepsEntry = now.entry): Shown => {
    const last = now.trail.at(-1);
    const to = last ?? stepsBefore(from, ahead);
    return to ? arrive(now, from, to, now.trail.slice(0, -1)) : now;
  };

  const leaves = trail.length === 0 && stepsBefore(entry, ahead) === null;
  useBack(!leaves, () => {
    if (!saving) setShown(goBack);
  });

  async function save() {
    // Its time has come since the page was drawn: it is no plan any more, and its score and its RPE are asked.
    if (ahead && !proposal && !stepsIsAhead(performed, minuteNow())) {
      return setShown((now) => arrive(now, now.entry, { step: "end", part: 0 }, [...now.trail, now.entry.at]));
    }
    if (pressed.current) return;
    pressed.current = true;
    setSaving(true);
    setFailed(false);
    try {
      const { data } = source;
      const [all, athlete, held] = [await allMovements(data), await theAthlete(data), await allRecords(data)];
      const { recorded, errors } = newSessionRecord(
        { performed, notes: entry.notes, rpe: entry.rpe, parts: stepsPartForms(entry.parts, ahead), proposal },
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
      // A session of an Open Gym keeps where it is, unless its Renfo was made for another area.
      const { booked } = entry;
      const area = booked && isOpenGym(booked) && stepsIsAtClass(entry) ? areaOfClass(booked) : null;
      const session = { ...recorded.session, areaKey: recorded.session.areaKey ?? area };
      keeper.flush();
      await keeper.stop();
      await data.write(
        ...recorded.movements.map((movement) => saved(movements, movement)),
        saved(sessions, session),
        ...recorded.removed.map(({ id }) => remove(records, id)),
        ...recorded.added.map((record) => saved(records, record)),
        forgotten(NEW_SESSION),
      );
      addedMovements.ask(recorded.movements);
      tellSaved(session, recorded.added);
      openInPlace((address) => !isTab(address), `/sessions/${session.id}`);
    } catch {
      // Nothing was written: the entry is still there, and its draft too.
      setFailed(true);
    } finally {
      pressed.current = false;
      setSaving(false);
    }
  }

  /** The first page that has something wrong says it, as each page does before « Continuer ». */
  function refuse(errors: readonly FormError[]) {
    const places = errors.map((each) => ({
      ...stepsRefusedAt(entry, each.part, each.part === null ? fieldOf(each) : partFormViewFieldOf(each)),
      code: each.code,
    }));
    const first = stepsFirstRefused(places);
    const code = places.find((each) => each === first)?.code;
    if (!first || !code) return;
    const today = frenchDay(localNow().day, "d MMMM yyyy");
    const message = code === "dateInFuture" || code === "dateInPast" ? errorText(code, today) : errorText(code);
    setShown((now) => ({
      ...arrive(now, now.entry, first.at, [...now.trail, now.entry.at]),
      error: { field: first.field, message },
    }));
  }

  const step: Step = {
    entry,
    at: entry.at,
    source,
    ahead,
    performed,
    error,
    saving,
    change: (change) => setShown((now) => ({ ...now, entry: change(now.entry) })),
    fail: (wrong) => setShown((now) => ({ ...now, error: wrong })),
    go: (to, from) => setShown((now) => arrive(now, from ?? now.entry, to, [...now.trail, now.entry.at])),
    next: (from) =>
      setShown((now) => {
        const given = from ?? now.entry;
        const with_ = now.entry.at.step === "rpe" ? { ...given, asked: true } : given;
        const to = stepsNext(with_, ahead);
        return to ? arrive(now, with_, to, [...now.trail, now.entry.at]) : goBack(now, with_);
      }),
    restart: (from) => setShown((now) => arrive(now, from, from.at, [])),
    save: () => void save(),
    ...(proposal && {
      proposal: {
        changed: stepsEntryIsChanged(entry, asked),
        forget: async () => {
          keeper.keep(null);
          keeper.flush();
          await keeper.stop();
        },
      },
    }),
  };
  const Content = steps[entry.at.step];
  return (
    <div className="stack">
      {onErase && visit === 0 && (
        <Alert
          role="status"
          action={
            <Button small onClick={onErase}>
              {texts("Draft.Discard")}
            </Button>
          }
        >
          {texts("Draft.Restored")}
        </Alert>
      )}
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      <StepContext value={step}>{Content && <Content key={visit} />}</StepContext>
    </div>
  );
}

/** `FieldOf` of SessionFormModel.cs, for an error of the session itself. */
const fieldOf = ({ code }: FormError) =>
  code === "partCountInvalid" || code === "onlyRests" ? "add-h" : code.startsWith("date") ? "date" : "notes";
