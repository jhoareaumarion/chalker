import { Alert } from "../components/Alert";
import storageFr from "../texts/storage.fr.json";
import { common, reader } from "../texts/texts";

const texts = reader(storageFr);

const words = {
  newer: ["Newer", "Newer.Note"],
  migration: ["Migration", "Migration.Note"],
  other: ["Other", "Other.Note"],
} as const;

/** In place of every screen: without its data, the app would look empty. */
export function StorageProblem({ problem }: { problem: keyof typeof words }) {
  const [title, note] = words[problem];
  return (
    <main className="page">
      <div className="stack">
        <h1>{common("App.Name")}</h1>
        <Alert kind="error" role="alert" title={texts(title)}>
          <p>{texts(note)}</p>
        </Alert>
      </div>
    </main>
  );
}
