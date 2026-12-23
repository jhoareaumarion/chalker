/** A progress, beside its numbers. `name`: « 13 skills acquis sur 27 ». */
export function ProgressBar({ value, max, name }: { value: number; max: number; name: string }) {
  return <progress className="progress-bar" value={value} max={max} aria-label={name} />;
}
