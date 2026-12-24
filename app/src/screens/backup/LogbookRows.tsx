import { backing } from "../../backup/automatically";
import { rowNote, texts } from "../../backup/words";
import { Icon } from "../../components/Icon";
import { Row } from "../../components/Row";
import { useStore } from "../../store";

/** The rows of « Ton carnet », in Profil, that keep it safe (3 to 3b of sauvegarde-ecrans.html). */
export function LogbookRows() {
  const state = useStore(backing);
  const { note, warns } = rowNote(state);
  return (
    <>
      <Row
        href={state.on ? "#/profile/backups" : "#/profile/backups/on"}
        title={texts("Backups")}
        note={
          <>
            {warns && <Icon name="i-warn" small />} {note}
          </>
        }
      />
      <Row href="#/profile/file" title={texts("File")} note={texts("File.Note")} />
    </>
  );
}
