import { catalogues } from "../../src/catalogues";
import archiveText from "./from-the-server/archive.json?raw";
import exportText from "./from-the-server/export.json?raw";

// What the server really answers (AppExportTests writes the files), and a site that gives it, or something else.

export { archiveText, exportText };

// biome-ignore lint/suspicious/noExplicitAny: the tests change it, to be wrong on purpose.
export type Loose = any;

export const exported = (): Loose => JSON.parse(exportText);
export const archived = (): Loose => JSON.parse(archiveText);

export const copyCatalogues = {
  movements: catalogues.movements,
  aliases: catalogues.aliases,
  skills: catalogues.skills,
};

/** Text cut into pieces of a few bytes, in the middle of a letter too. */
export async function* pieces(text: string, size = 100): AsyncGenerator<Uint8Array> {
  const bytes = new TextEncoder().encode(text);
  for (let at = 0; at < bytes.length; at += size) yield bytes.slice(at, at + size);
}

export type Answer = (path: string) => AsyncIterable<Uint8Array>;

/** A site that answers with these documents, the archive in parts of two records as the real one cuts it. */
export function siteOf(document = exported(), records: Loose[] = archived().wearableRecords) {
  const paths: string[] = [];
  const answer: Answer = (path) => {
    paths.push(path);
    if (path === "/export") return pieces(JSON.stringify(document));
    const after = new URL(path, "http://site").searchParams.get("after") ?? "";
    const rest = records.toSorted((a, b) => (a.id < b.id ? -1 : 1)).filter(({ id }) => id > after);
    const part = rest.slice(0, 2);
    return pieces(
      JSON.stringify({ format: 1, wearableRecords: part, next: rest.length > 2 ? part.at(-1)?.id : null }),
      5000,
    );
  };
  return { paths, source: { read: answer } };
}
