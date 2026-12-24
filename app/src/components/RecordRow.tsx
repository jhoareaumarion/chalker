import type { ReactNode } from "react";
import { classes } from "./classes";
import { Gain } from "./Gain";
import { RecordTag } from "./RecordTag";
import { Tag } from "./Tag";

export interface RecordRowProps {
  /** « 105 kg ». */
  load: string;
  /** "current": the record today; "past": it was the record on its day. */
  record?: "current" | "past";
  /** « +2,5 kg ». */
  gain?: string;
  /** « 14 nov. 2026 ». */
  date: string;
  /** « 1,24 × ton poids », then « (84,5 kg) ». */
  ratio?: { value: string; weight: string };
  /** « Meilleur ratio »: the record with the best ratio to the weight, when it is not the current one. */
  tag?: string;
  note?: ReactNode;
  /** « Modifier »: a TextLink. */
  action?: ReactNode;
}

/** A load an athlete lifted, in the history of a lift: an item of List. */
export function RecordRow({ load, record, gain, tag, date, ratio, note, action }: RecordRowProps) {
  return (
    <li className={classes("record", record === "current" && "is-current")}>
      <p className="record-load">
        {load}
        {record && (
          <>
            {" "}
            <RecordTag current={record === "current"} />
          </>
        )}
        {gain && (
          <>
            {" "}
            <Gain>{gain}</Gain>
          </>
        )}
        {tag && (
          <>
            {" "}
            <Tag>{tag}</Tag>
          </>
        )}
      </p>
      <p className="num nowrap">{date}</p>
      {ratio && (
        <p className="num small record-ratio">
          <strong>{ratio.value}</strong> <span className="muted">{ratio.weight}</span>
        </p>
      )}
      <p className={classes("record-note", Boolean(note) && "muted")}>{note}</p>
      {action}
    </li>
  );
}
