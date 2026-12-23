import { componentTexts } from "../texts/texts";
import { Wheel } from "./Wheel";
import { WheelColumn } from "./WheelColumn";

export interface DurationWheelProps {
  /** « Durée ». */
  name: string;
  /** The names of the columns: « Durée : minutes », « Durée : secondes ». Without the second, whole minutes only. */
  minutesName: string;
  secondsName?: string;
  /** In seconds, as the bounds. */
  value: number;
  onChange: (seconds: number) => void;
  least: number;
  most: number;
}

const twoDigits = (value: number) => String(value).padStart(2, "0");
const minutes = (value: number) => componentTexts("Minutes", String(value));
const seconds = (value: number) => componentTexts("Seconds", String(value));

/**
 * A duration to choose, in minutes, or in minutes and seconds by 5. The usual ones go above it as Segments with the
 * look "tiles", on the same value. For the time of a result, TimeField.
 */
export function DurationWheel(props: DurationWheelProps) {
  const { name, minutesName, secondsName, value, onChange, least, most } = props;
  const set = (total: number) => onChange(Math.max(least, Math.min(most, total)));
  return (
    <Wheel name={name}>
      <WheelColumn
        name={minutesName}
        value={Math.floor(value / 60)}
        onChange={(chosen) => set(chosen * 60 + (secondsName ? value % 60 : 0))}
        least={secondsName ? Math.floor(least / 60) : Math.ceil(least / 60)}
        most={Math.floor(most / 60)}
        unit={componentTexts("Unit.Minutes")}
        spoken={minutes}
      />
      {secondsName && (
        <WheelColumn
          name={secondsName}
          value={value % 60}
          onChange={(chosen) => set(value - (value % 60) + chosen)}
          least={0}
          most={55}
          by={5}
          unit={componentTexts("Unit.Seconds")}
          written={twoDigits}
          spoken={seconds}
        />
      )}
    </Wheel>
  );
}
