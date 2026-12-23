import { Pictogram } from "./Pictogram";

/** A plate of the barbell, larger when it is heavier. */
export function PlatePictogram({ kg }: { kg: number }) {
  const radius = Math.round((9 + 11 * Math.sqrt(kg / 25)) * 10) / 10;
  return (
    <Pictogram
      drawing={`<circle class="lp-limb" cx="24" cy="24" r="${radius}"/><circle class="lp-solid" cx="24" cy="24" r="2.6"/>`}
    />
  );
}
