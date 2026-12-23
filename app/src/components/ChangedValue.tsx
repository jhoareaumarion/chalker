/** What was changed in a benchmark, before what it prescribes, struck through: « 35 kg », « 43 kg prescrits ». */
export function ChangedValue({ value, was }: { value?: string; was?: string }) {
  return (
    <>
      {value && <span className="changed">{value}</span>}
      {value && was && " "}
      {was && <span className="was">{was}</span>}
    </>
  );
}
