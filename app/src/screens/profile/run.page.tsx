import { useState } from "react";
import { Button } from "../../components/Button";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { page } from "../../page";
import {
  ATHLETE_BARS,
  ATHLETE_COUNTDOWNS,
  ATHLETE_PART_RESTS,
  type Athlete,
  athleteChooseBar,
  athleteChooseCountdown,
  athleteChoosePartRest,
} from "../../rules/athlete";
import { hearBeeps } from "../../run/sounds";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { SettingsForm } from "./SettingsForm";
import { texts } from "./texts";
import { backToProfile, useSave } from "./useSave";

// The settings of a run.

const options = (values: readonly number[], text: (value: number) => string) =>
  values.map((value) => ({ value: String(value), text: text(value) }));

const COUNTDOWNS = options(ATHLETE_COUNTDOWNS, (s) => texts("Run.Seconds", String(s)));
const BARS = options(
  ATHLETE_BARS.toSorted((a, b) => a - b),
  (kg) => texts("Run.Kg", String(kg)),
);
const RESTS = options(ATHLETE_PART_RESTS, (s) => texts("Run.Minutes", String(s / 60)));

function Form({ athlete }: { athlete: Athlete }) {
  const [countdown, setCountdown] = useState(String(athlete.countdownSeconds));
  const [bar, setBar] = useState(String(athlete.barKg));
  const [rest, setRest] = useState(String(athlete.partRestSeconds));
  const { busy, failed, run } = useSave();
  const submit = () =>
    run(async () => {
      const data = await database();
      const counted = athleteChooseCountdown(await data.athlete(), Number(countdown));
      const rested = counted && athleteChoosePartRest(counted, Number(rest));
      const chosen = rested && athleteChooseBar(rested, Number(bar));
      if (!chosen) return;
      await data.write(save(athletes, chosen));
      backToProfile(texts("Run.Saved"));
    });
  return (
    <SettingsForm title={texts("Run.Title")} busy={busy} failed={failed} onSave={submit}>
      <SegmentedChoice
        label={texts("Run.Countdown")}
        hint={texts("Run.Hint")}
        options={COUNTDOWNS}
        value={countdown}
        onChange={setCountdown}
      />
      <SegmentedChoice label={texts("Run.Bar")} options={BARS} value={bar} onChange={setBar} />
      <Button block onClick={() => hearBeeps(Number(countdown))}>
        {texts("Run.Hear")}
      </Button>
      <SegmentedChoice label={texts("Run.PartRest")} options={RESTS} value={rest} onChange={setRest} />
    </SettingsForm>
  );
}

function Run() {
  const athlete = useData(theAthlete);
  return athlete && <Form athlete={athlete} />;
}

export default page("/profile/run", Run);
