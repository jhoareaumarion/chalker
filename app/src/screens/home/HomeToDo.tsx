import type { ReactNode } from "react";
import { LinkButton } from "../../components/LinkButton";
import { RateChip } from "../../components/RateChip";
import { type Rpe, RpeChip } from "../../components/RpeChip";
import { RunChip } from "../../components/RunChip";
import { TitleRow } from "../../components/TitleRow";
import { ToDoCard } from "../../components/ToDoCard";
import { ToDoRow } from "../../components/ToDoRow";
import type { Booking } from "../../rules/bookings";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { type HomeToDo as ToDo, toDoCardMovements, toDoCardResult } from "../../rules/home-to-do";
import type { Movements } from "../../rules/movement";
import { type PartText, partTextLiftName, partTextNames, partTextTitle } from "../../rules/part-text";
import type { Session } from "../../rules/session";
import { sessionDateTime } from "../../rules/session-date";
import { isRunOffered } from "../../run/offered";
import { BookedToDo } from "../bookings/BookedToDo";
import { dateShown } from "../sessions/words";
import { stepsTexts, texts } from "./texts";

export interface HomeToDoProps {
  toDo: ToDo;
  /** The next booked class with nothing prepared. */
  booked?: Booking | null;
  /** The PR offers waiting. */
  offers: number;
  today: Day;
  words: PartText;
  movements: Movements;
}

/** « À faire ». « Lancer » on a session of today, « Valider » on one that has passed (#813). */
export function HomeToDo({ toDo, booked = null, offers, today, words, movements }: HomeToDoProps) {
  const card = (session: Session) => (
    <SessionToDo key={session.id} session={session} today={today} words={words} movements={movements} />
  );
  const waiting = [...toDo.toRate, ...toDo.pastPlans];
  const bookedCard = booked && <BookedToDo key={booked.id} booking={booked} today={today} />;
  // What is of today comes first.
  const cards = [
    ...(toDo.shown ? [card(toDo.shown)] : []),
    ...(bookedCard && booked.day === today ? [bookedCard] : []),
    ...waiting.map(card),
    ...(bookedCard && booked.day !== today ? [bookedCard] : []),
  ];
  // « Nouvelle séance » in every case (ADR 0052): the action of the page unless a session of today or a class waits.
  const add = (
    <div className="btn-row">
      <LinkButton look={toDo.shown || booked ? undefined : "primary"} icon="i-plus" href="#/sessions/choose">
        {stepsTexts("New.Button")}
      </LinkButton>
    </div>
  );
  if (cards.length === 0 && offers === 0) {
    return (
      <section className="stack-sm">
        <TitleRow>
          <h2>{texts("ToDo.Title")}</h2>
        </TitleRow>
        <p className="muted">{texts("ToDo.Nothing")}</p>
        {add}
      </section>
    );
  }
  return (
    <ToDoRow title={texts("ToDo.Title")} after={add}>
      {cards}
      {offers > 0 && (
        <ToDoCard
          title={texts(offers === 1 ? "ToDo.Offers.One" : "ToDo.Offers.Many", String(offers))}
          context={texts("ToDo.Offers.Text")}
          action={
            <LinkButton small stretched icon="i-trophy" href="#/records/offers">
              {texts("ToDo.Offers.See")}
            </LinkButton>
          }
        />
      )}
    </ToDoRow>
  );
}

interface SessionToDoProps {
  session: Session;
  today: Day;
  words: PartText;
  movements: Movements;
}

function SessionToDo({ session, today, words, movements }: SessionToDoProps) {
  const parts = session.parts.toSorted((a, b) => a.position - b.position);
  const lifts = session.plannedLifts.map((id) => partTextLiftName(movements, id));
  const title = partTextNames(words, session.plannedSkills, lifts, parts, (part) => partTextTitle(words, part));
  const planned = session.isPlanned ? toDoCardMovements(parts, movements) : null;
  const name = title.join(" + ");
  const href = `#/sessions/${session.id}`;
  const day = dateShown(session.performedOn);
  let context: string;
  let action: ReactNode = null;
  if (session.isPlanned) {
    context =
      session.performedOn === today
        ? texts("ToDo.PlannedToday")
        : texts("ToDo.Plan", frenchDay(session.performedOn, texts("ToDo.PlanDate")));
    if (session.performedOn === today) {
      if (isRunOffered(session, today)) action = <RunChip href={`${href}/run`} session={name} day={day} />;
    } else {
      action = (
        <LinkButton small icon="i-check" href={`${href}/edit`} name={texts("ToDo.Validate.Label", name, day)}>
          {texts("ToDo.Validate")}
        </LinkButton>
      );
    }
  } else {
    const result = toDoCardResult(words, parts, movements) ?? sessionDateTime(session.performedAt);
    context = `${texts(session.performedOn === today ? "ToDo.DoneToday" : "ToDo.DoneYesterday")} · ${result}`;
    action =
      session.rpe === null ? (
        <RateChip href={`${href}/rpe`} session={name} day={day} />
      ) : (
        <RpeChip rpe={session.rpe as Rpe} />
      );
  }
  return (
    <ToDoCard
      href={href}
      title={name}
      context={context}
      {...(planned &&
        planned.names.length > 0 && {
          movements: {
            names: planned.names.join(", "),
            ...(planned.more > 0 && { more: texts("ToDo.More", String(planned.more)) }),
          },
        })}
      action={action}
    />
  );
}
