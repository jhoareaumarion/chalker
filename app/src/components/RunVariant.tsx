import { Icon } from "./Icon";

/** Another movement is done in place of the planned one: « Variante 4 sur 7 », and « Revenir à Push-up ». */
export function RunVariant({ place, back, onBack }: { place: string; back: string; onBack: () => void }) {
  return (
    <div className="run-variant">
      <p>{place}</p>
      <button type="button" className="btn btn-sm run-back" onClick={onBack}>
        <Icon name="i-back" />
        <span>{back}</span>
      </button>
    </div>
  );
}
