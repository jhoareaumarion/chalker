import { type ReactNode, useState } from "react";
import { localNow, useToday } from "../../clock";
import { DateField } from "../../components/DateField";
import { ErrorSummary } from "../../components/ErrorSummary";
import { openInPlace } from "../../navigation";
import {
  BODY_WEIGHT_INPUT_MAX_KG,
  BODY_WEIGHT_INPUT_MIN_KG,
  type BodyWeight,
  type BodyWeightError,
  bodyWeightInputValidate,
} from "../../rules/body-weight";
import type { Day } from "../../rules/days";
import { weightFormSave } from "../../rules/weights";
import { remove, save } from "../../storage/database";
import { newId } from "../../storage/ids";
import { database } from "../../storage/storage";
import { bodyWeights } from "../../storage/tables";
import { MeasureWheel } from "./MeasureWheel";
import { say } from "./notice";
import { SettingsForm } from "./SettingsForm";
import { kg, longDay, texts } from "./texts";
import { useSave } from "./useSave";

/** Closes the pages of the weights, and opens their list, which says what was done. */
export function backToWeights(said: string) {
  openInPlace((address) => address.startsWith("/profile/weight"), "/profile/weight");
  say({ page: "/profile/weight", text: said });
}

/** The fields of a weight, to add one or to correct one: _WeightFields.cshtml and WeightFormModel.cs. */
export function WeightForm({
  title,
  corrected,
  startKg,
  startDay,
  tiles,
  children,
}: {
  title: string;
  /** The typed weight that is corrected; null for a new one. */
  corrected: BodyWeight | null;
  startKg: number;
  startDay: Day;
  tiles?: readonly number[] | undefined;
  /** Before « Enregistrer ». */
  children?: ReactNode;
}) {
  const today = useToday();
  const [weight, setWeight] = useState(startKg);
  const [day, setDay] = useState<string>(startDay);
  const [refused, setRefused] = useState<{ readonly errors: readonly BodyWeightError[]; readonly times: number }>();
  const [dateField, setDateField] = useState<HTMLDivElement | null>(null);
  const { busy, failed, run } = useSave();

  const message = (error: BodyWeightError) =>
    error === "weightInvalid"
      ? texts("Weight.Error.Invalid", String(BODY_WEIGHT_INPUT_MIN_KG), String(BODY_WEIGHT_INPUT_MAX_KG))
      : error === "dateRequired"
        ? texts("Weight.Error.DateRequired")
        : texts("Weight.Error.DateInFuture", longDay(today));
  const dateError = refused?.errors.find((error) => error !== "weightInvalid");

  const submit = () =>
    run(async () => {
      const data = await database();
      const now = { instant: new Date(), ...localNow() };
      const { value, errors } = bodyWeightInputValidate(weight.toFixed(1), day || null, now.day);
      if (!value) return setRefused({ errors, times: (refused?.times ?? 0) + 1 });
      // One typed weight a day: the one of the day gives way.
      const ofDay = await data.all(bodyWeights, "source is null and measured_on = ?", value.measuredOn);
      const { saved, removed, replacedKg } = weightFormSave(ofDay, corrected, value, now, newId);
      await data.write(...(removed ? [remove(bodyWeights, removed)] : []), save(bodyWeights, saved));
      backToWeights(
        replacedKg
          ? texts("Weight.Replaced", kg(value.weightKg), kg(replacedKg))
          : texts("Weight.Saved", kg(value.weightKg)),
      );
    });

  return (
    <SettingsForm title={title} form busy={busy} failed={failed} onSave={submit}>
      {refused && (
        <ErrorSummary
          key={refused.times}
          title={
            refused.errors.length === 1
              ? texts("Weight.Refused.One")
              : texts("Weight.Refused.Other", String(refused.errors.length))
          }
          errors={refused.errors.map((error) => ({
            text: message(error),
            onSelect: () =>
              (error === "weightInvalid"
                ? document.querySelector<HTMLElement>("#contenu [role=spinbutton]")
                : dateField?.querySelector("input")
              )?.focus(),
          }))}
        />
      )}
      <MeasureWheel
        measure="Weight"
        value={weight}
        onChange={setWeight}
        least={BODY_WEIGHT_INPUT_MIN_KG}
        most={BODY_WEIGHT_INPUT_MAX_KG}
        tiles={tiles}
      />
      <div ref={setDateField}>
        <DateField
          label={texts("Weight.Date")}
          value={day}
          onChange={setDay}
          max={today}
          error={dateError && message(dateError)}
        />
      </div>
      {children}
    </SettingsForm>
  );
}
