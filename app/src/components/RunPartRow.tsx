/** A part of a run on « Ta séance »: its name, where it stands, and the way to it. */
export function RunPartRow({ title, status, onOpen }: { title: string; status: string; onOpen: () => void }) {
  return (
    <button type="button" className="btn run-part-row" onClick={onOpen}>
      <strong>{title}</strong>
      <span>{status}</span>
    </button>
  );
}
