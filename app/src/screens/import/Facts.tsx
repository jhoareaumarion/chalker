/** Terms with their values at the end of the line. */
export function Facts({ items }: { items: readonly { readonly term: string; readonly value: string }[] }) {
  return (
    <dl className="stack-sm">
      {items.map(({ term, value }) => (
        <div className="title-row" key={`${term} ${value}`}>
          <dt className="muted small">{term}</dt>
          <dd>
            <strong>{value}</strong>
          </dd>
        </div>
      ))}
    </dl>
  );
}
