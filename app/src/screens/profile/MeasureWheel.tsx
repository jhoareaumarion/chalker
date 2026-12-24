import { Segments } from "../../components/Segments";
import { Wheel } from "../../components/Wheel";
import { WheelColumn } from "../../components/WheelColumn";
import { texts } from "./texts";

/** « 74,5 » by tenths, « 178 » by ones: what the column shows. */
const written = (value: number, by: number) => (by < 1 ? value.toFixed(1).replace(".", ",") : String(value));

/** A height or a weight on its wheel, with values in one tap for a first weight: _Measure.cshtml. */
export function MeasureWheel({
  measure,
  value,
  onChange,
  least,
  most,
  tiles,
}: {
  measure: "Height" | "Weight";
  value: number;
  onChange: (value: number) => void;
  least: number;
  most: number;
  tiles?: readonly number[] | undefined;
}) {
  const by = measure === "Weight" ? 0.1 : 1;
  const label = texts(`${measure}.Label`);
  return (
    <fieldset className="field">
      <legend className="label">{label}</legend>
      <div className="stack-sm">
        {tiles && (
          <Segments
            name={texts("Weight.Tiles")}
            look="tiles-4"
            options={tiles.map((tile) => ({ value: String(tile), text: written(tile, by) }))}
            value={String(value)}
            onChange={(tile) => onChange(Number(tile))}
          />
        )}
        <Wheel name={label}>
          <WheelColumn
            name={texts(`${measure}.Wheel`)}
            value={value}
            onChange={onChange}
            least={least}
            most={most}
            by={by}
            unit={measure === "Weight" ? "kg" : "cm"}
            written={(shown) => written(shown, by)}
            spoken={(shown) => texts(`${measure}.Spoken`, written(shown, by))}
          />
        </Wheel>
      </div>
    </fieldset>
  );
}
