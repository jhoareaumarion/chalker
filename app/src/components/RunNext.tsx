/** What comes after the step being done: « Ensuite », « Repos », « 1:30 ». */
export function RunNext({ title, name, detail }: { title: string; name: string; detail: string }) {
  return (
    <div className="card card-flat run-next">
      <p className="eyebrow">{title}</p>
      <p className="run-next-name">{name}</p>
      <p>{detail}</p>
    </div>
  );
}
