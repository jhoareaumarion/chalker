import { type ReactNode, useId } from "react";
import { trainingTexts as texts } from "../texts/texts";

// The two scales of « Ton ressenti » (ADR 0070 section 3). Their words do not change once athletes have answered: a
// change of words is a change of scale.

export interface FeelFieldProps {
  scale: "fatigue" | "soreness";
  /** Null without an answer. 0 is one. */
  value: number | null;
  /** Null when the athlete takes the answer back. */
  onChange: (value: number | null) => void;
}

const figure = (drawing: ReactNode) => (
  <svg className="feel-fig" viewBox="0 0 48 48" aria-hidden="true" focusable="false">
    {drawing}
  </svg>
);

// The five drawings of the fatigue scale, redrawn (Micklewright et al., 2017, CC BY 4.0).
const rested = figure(
  <>
    <circle cx="24" cy="13" r="6" />
    <path d="M24 19v14M24 33l-6 11M24 33l6 11M24 23L12 13M24 23l12-10" />
  </>,
);
const little = figure(
  <>
    <circle cx="24" cy="10" r="6" />
    <path d="M24 16v15M24 31l-6 13M24 31l6 13M24 19l-6 5v7M24 19l6 5v7" />
  </>,
);
const moderate = figure(
  <>
    <circle cx="24" cy="13" r="6" />
    <path d="M24 19v13M24 32l-7 12M24 32l7 12M24 22l-7 6 1 8M24 22l7 6-1 8" />
  </>,
);
const very = figure(
  <>
    <path d="M8 4v40" />
    <circle cx="21" cy="14" r="6" />
    <path d="M24 19l6 13M30 32l-4 12M30 32l9 12M25 22L8 21M26 25L8 25" />
  </>,
);
const exhausted = figure(
  <>
    <circle cx="38" cy="34" r="6" />
    <path d="M32 37H16M16 37L4 34M16 37L4 41M29 37l-6 5h9" />
  </>,
);

interface Level {
  /** « 2–3 » in the whole scale, where one description covers several numbers. */
  numbers: string;
  values: readonly number[];
  text: string;
  drawing?: ReactNode;
}

const level = (text: string, values: readonly number[], drawing?: ReactNode): Level => ({
  numbers: values.length > 1 ? `${values[0]}–${values.at(-1)}` : String(values[0]),
  values,
  text,
  drawing,
});

const fatigue: readonly Level[] = [
  level(texts("Feel.Fatigue.0"), [0], rested),
  level(texts("Feel.Fatigue.2"), [2, 3], little),
  level(texts("Feel.Fatigue.4"), [4, 5, 6], moderate),
  level(texts("Feel.Fatigue.7"), [7, 8], very),
  level(texts("Feel.Fatigue.10"), [10], exhausted),
];

const soreness: readonly Level[] = ([0, 1, 2, 3, 4, 5, 6] as const).map((value) =>
  level(texts(`Feel.Soreness.${value}`), [value]),
);

const scales = {
  fatigue: {
    look: "feel",
    most: 10,
    levels: fatigue,
    /** The numbers without a description: between which two they stand. */
    between: [level(texts("Feel.Fatigue.1"), [1]), level(texts("Feel.Fatigue.9"), [9])],
    question: texts("Feel.Fatigue.Question"),
    hint: null,
    ends: [texts("Feel.Fatigue.Least"), texts("Feel.Fatigue.Most")],
    credit: texts("Feel.Fatigue.Credit"),
  },
  soreness: {
    look: "feel feel-6",
    most: 6,
    levels: soreness,
    between: [],
    question: texts("Feel.Soreness.Question"),
    hint: texts("Feel.Soreness.Hint"),
    ends: [texts("Feel.Soreness.Least"), texts("Feel.Soreness.Most")],
    credit: texts("Feel.Soreness.Credit"),
  },
} as const;

/** One question of the athlete's state: its numbers, what the chosen one means, and the whole scale folded. */
export function FeelField({ scale, value, onChange }: FeelFieldProps) {
  const id = useId();
  const { look, most, levels, between, question, hint, ends, credit } = scales[scale];
  const numbers = Array.from({ length: most + 1 }, (_, number) => number);
  const all = [...levels, ...between];
  const words = (number: string, { drawing, text }: Level) => (
    <>
      {drawing}
      <span>
        <strong className="num">{number}</strong>
        {" · "}
        {text}
      </span>
    </>
  );
  return (
    <fieldset className={look}>
      <legend>
        {question} <span className="optional">{texts("Feel.Optional")}</span>
      </legend>
      {hint && <p className="hint">{hint}</p>}
      <div className="feel-grid">
        {numbers.map((number) => (
          <div key={number} className="feel-item">
            <input
              type="radio"
              id={`${id}-${number}`}
              name={id}
              value={number}
              checked={number === value}
              onChange={() => onChange(number)}
            />
            <label htmlFor={`${id}-${number}`} className="num">
              {number}
            </label>
          </div>
        ))}
      </div>
      <p className="feel-ends small muted" aria-hidden="true">
        <span>{ends[0]}</span>
        <span>{ends[1]}</span>
      </p>
      <div aria-live="polite">
        {/* All there: the stylesheet shows the one of the chosen number. */}
        {numbers.map((number) => {
          const found = all.find(({ values }) => values.includes(number));
          return (
            found && (
              <p key={number} className="feel-say" data-v={number}>
                {words(String(number), found)}
              </p>
            )
          );
        })}
      </div>
      <label className="check feel-clear">
        <input type="radio" name={id} value="" checked={value === null} onChange={() => onChange(null)} />{" "}
        <span>{texts("Feel.Clear")}</span>
      </label>
      <details className="feel-all">
        <summary>{texts("Feel.All")}</summary>
        <ul>
          {levels.map((each) => (
            <li key={each.numbers}>{words(each.numbers, each)}</li>
          ))}
        </ul>
        <p className="muted small">{credit}</p>
      </details>
    </fieldset>
  );
}
