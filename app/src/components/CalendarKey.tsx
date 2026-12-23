import { trainingTexts } from "../texts/texts";

/** What the marks of a Calendar mean. */
export function CalendarKey() {
  return (
    <p className="cal-key hint">
      <span>
        <i className="cal-dot is-done" aria-hidden="true" /> {trainingTexts("Calendar.Done")}
      </span>
      <span>
        <i className="cal-dot" aria-hidden="true" /> {trainingTexts("Calendar.Planned")}
      </span>
    </p>
  );
}
