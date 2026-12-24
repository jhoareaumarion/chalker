import { type FormEvent, type ReactNode, useRef, useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { DateField } from "../../components/DateField";
import { ErrorSummary } from "../../components/ErrorSummary";
import { NumberField } from "../../components/NumberField";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { TextArea } from "../../components/TextArea";
import type { RecordValues } from "../../data/records";
import { BACK } from "../../navigation";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { REP_MAX_RECORD_REP_CHOICES } from "../../rules/rep-max-record";
import { REP_MAX_RECORD_NOTE_MAX_LENGTH, type RepMaxError } from "../../rules/rep-max-record-rules";
import { common } from "../../texts/texts";
import { recordTexts as texts } from "./recordTexts";
import { useAction } from "./useAction";

// What the forms of a record share (Prs/_RecordFields.cshtml and _RecordErrors.cshtml of the site).

type FieldName = "lift" | "reps" | "load" | "date" | "note";

const fieldOf: Record<RepMaxError, FieldName> = {
  liftRequired: "lift",
  repsRequired: "reps",
  loadRequired: "load",
  loadNotANumber: "load",
  loadTooPrecise: "load",
  loadOutOfRange: "load",
  dateRequired: "date",
  dateInFuture: "date",
  noteTooLong: "note",
};

export interface RecordFormProps {
  title: string;
  today: Day;
  initial: RecordValues;
  /** The lift above the fields: a choice with its error, or its name. */
  lift: (error: string | undefined) => ReactNode;
  submit: string;
  /** Writes: the errors of a form it refused, else it leaves the page. */
  onSubmit: (values: RecordValues) => Promise<readonly RepMaxError[] | null>;
  /** Above the button that sends the form. */
  children?: ReactNode;
}

export function RecordForm({ title, today, initial, lift, submit, onSubmit, children }: RecordFormProps) {
  const [values, setValues] = useState(initial);
  const [refused, setRefused] = useState<{ times: number; errors: readonly RepMaxError[] }>({ times: 0, errors: [] });
  const [failed, setFailed] = useState(false);
  const { busy, run } = useAction();
  const form = useRef<HTMLFormElement>(null);

  const change = (changed: Partial<RecordValues>) => setValues((now) => ({ ...now, ...changed }));
  const said = (error: RepMaxError) =>
    texts(`Error.${error}`, ...(error === "dateInFuture" ? [frenchDay(today, "d MMMM yyyy")] : []));
  const errorOf = (field: FieldName) => {
    const error = refused.errors.find((e) => fieldOf[e] === field);
    return error && said(error);
  };
  const goTo = (field: FieldName) =>
    form.current?.querySelector<HTMLElement>(`[data-field="${field}"] :is(input, select, textarea)`)?.focus();

  function send(event: FormEvent) {
    event.preventDefault();
    run(async () => {
      setFailed(false);
      try {
        const errors = await onSubmit(values);
        if (errors) setRefused(({ times }) => ({ times: times + 1, errors }));
      } catch {
        // Nothing was written: the form stays, with what was typed.
        setFailed(true);
      }
    });
  }

  return (
    <form ref={form} className="stack-lg" noValidate onSubmit={send}>
      <BackTitle href={BACK} title={title} />
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      {refused.errors.length > 0 && (
        <ErrorSummary
          key={refused.times}
          title={
            refused.errors.length === 1
              ? texts("Errors.Title.One")
              : texts("Errors.Title.Other", String(refused.errors.length))
          }
          errors={refused.errors.map((error) => ({ text: said(error), onSelect: () => goTo(fieldOf[error]) }))}
        />
      )}
      <div data-field="lift">{lift(errorOf("lift"))}</div>
      <div data-field="reps">
        <SegmentedChoice
          label={texts("Record.Reps")}
          error={errorOf("reps")}
          options={REP_MAX_RECORD_REP_CHOICES.map((n) => ({ value: String(n), text: `${n}RM` }))}
          value={values.reps === null ? null : String(values.reps)}
          onChange={(reps) => change({ reps: Number(reps) })}
        />
      </div>
      <div data-field="load">
        <NumberField
          label={texts("Record.Load")}
          hint={texts("Record.Load.Hint")}
          error={errorOf("load")}
          value={values.load}
          onChange={(load) => change({ load })}
          unit={texts("Unit.Kg")}
          decimal
          width={6}
          maxLength={6}
        />
      </div>
      <div data-field="date">
        <DateField
          label={texts("Record.Date")}
          error={errorOf("date")}
          value={values.date}
          onChange={(date) => change({ date })}
          max={today}
        />
      </div>
      <div data-field="note">
        <TextArea
          label={texts("Record.Note")}
          optional
          error={errorOf("note")}
          value={values.note}
          onChange={(note) => change({ note })}
          rows={2}
          maxLength={REP_MAX_RECORD_NOTE_MAX_LENGTH}
        />
      </div>
      {children}
      <ActionBar>
        <Button type="submit" look="primary" icon="i-check" busy={busy}>
          {submit}
        </Button>
      </ActionBar>
    </form>
  );
}
