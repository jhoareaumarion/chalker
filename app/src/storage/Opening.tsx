import { useEffect, useState } from "react";
import { Alert } from "../components/Alert";
import storageFr from "../texts/storage.fr.json";
import { common, reader } from "../texts/texts";

const texts = reader(storageFr);

/** An opening is shorter than this, and shows nothing: something that flashes would only worry. */
const LONG = 2000;

/** Until the data is open. A step that never ends must not leave the screen empty. */
export function Opening() {
  const [long, setLong] = useState(false);
  useEffect(() => {
    const timer = setTimeout(() => setLong(true), LONG);
    return () => clearTimeout(timer);
  }, []);
  if (!long) return null;
  return (
    <main className="page">
      <div className="stack">
        <h1>{common("App.Name")}</h1>
        <Alert role="status" title={texts("Opening")}>
          <p>{texts("Opening.Note")}</p>
        </Alert>
      </div>
    </main>
  );
}
