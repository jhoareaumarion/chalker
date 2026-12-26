import { changelogSource } from "../../changelog/source";
import { Row } from "../../components/Row";
import { changelogTexts as texts } from "./words";

/** The row of Profil that leads to « Nouveautés », as on the site. */
export function ChangelogLink() {
  const { installed } = changelogSource;
  return <Row href="#/changelog" title={texts("Title")} note={installed && texts("Installed", installed)} />;
}
