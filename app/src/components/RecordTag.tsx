import { componentTexts } from "../texts/texts";
import { Icon } from "./Icon";
import { Tag } from "./Tag";

/** Beside a record: « PR actuel », or « Ancien PR » when it was the record on its day. */
export function RecordTag({ current }: { current: boolean }) {
  return current ? (
    <span className="tag tag-pr">
      <Icon name="i-star" small /> {componentTexts("Record.Current")}
    </span>
  ) : (
    <Tag look="pr-past">{componentTexts("Record.Past")}</Tag>
  );
}
