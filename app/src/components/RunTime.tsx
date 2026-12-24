import { ProgressBar } from "./ProgressBar";
import { Tag } from "./Tag";

export interface RunTimeProps {
  /** « 18:00/45:00 ». */
  children: string;
  /** « Temps écoulé sur la durée prévue ». */
  name: string;
  /** The share that is done, from 0 to 1, and « Fin prévue à 19:12 »; null while the length of the run is not known. */
  planned: { share: number; end: string } | null;
}

/** Where a run is in its planned time. */
export function RunTime({ children, name, planned }: RunTimeProps) {
  return (
    <div className="run-gauge">
      {planned && <ProgressBar value={planned.share} max={1} name={name} />}
      <p>
        <strong>{children}</strong>
        {planned && <Tag>{planned.end}</Tag>}
      </p>
    </div>
  );
}
