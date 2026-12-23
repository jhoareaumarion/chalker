import { trainingTexts } from "../texts/texts";

/** A difference with an earlier result: « −24 s · −8,1 % ». The triangle says better or worse. */
export function Delta({ better, children }: { better: boolean; children: string }) {
  return (
    <span className={`${better ? "delta-up" : "delta-down"} num`}>
      <svg className="delta-mark" viewBox="0 0 10 10" aria-hidden="true" focusable="false">
        <path d={better ? "M5 1L9.5 9H0.5Z" : "M5 9L9.5 1H0.5Z"} />
      </svg>
      {children}
      <span className="visually-hidden"> {trainingTexts(better ? "Better" : "Worse")}</span>
    </span>
  );
}
