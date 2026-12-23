export interface PartTabsProps<Id extends string> {
  /** « Parties de la page ». */
  name: string;
  /** The id of the element that holds each part, and its name. */
  parts: readonly { id: Id; text: string }[];
  shown: Id;
  /** The screen shows that part alone; the page goes back to its top. */
  onShow: (id: Id) => void;
}

/** The parts of a page, one at a time: « Contenu », « Effort », « Corps ». It adds no step to go back through. */
export function PartTabs<Id extends string>({ name, parts, shown, onShow }: PartTabsProps<Id>) {
  return (
    <nav className="anchor-bar" aria-label={name}>
      <ul>
        {parts.map(({ id, text }) => (
          <li key={id}>
            <a
              href={`#${id}`}
              aria-current={id === shown ? "true" : undefined}
              onClick={(event) => {
                event.preventDefault();
                onShow(id);
                window.scrollTo(0, 0);
              }}
            >
              {text}
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}
