import { useEffect, useRef, useState } from "react";
import type { Database } from "../storage/database";
import { database } from "../storage/storage";

type Plain = string | number | boolean | null;

/** What a reader can be given besides the data: compared by value, so that a list made at each render is the same. */
export type Parameter = Plain | readonly Plain[];

/**
 * What a page shows, read from the data: the queries, then the rules. It is declared outside the components, and all that
 * its answer depends on is in the data or in its parameters, the day included.
 */
export type Reader<T, Parameters extends readonly Parameter[]> = (
  data: Database,
  ...parameters: Parameters
) => Promise<T>;

/**
 * What the reader gives; undefined until the first answer. It reads again when the data or a parameter changes, and
 * gives the former answer meanwhile. Under another page it does nothing, and looks for a change when back returns to it.
 * An error of the reader goes to the frame, which says so in place of the page.
 *
 *     const lift = useData(readLift, id, useToday());
 */
export function useData<T, const Parameters extends readonly Parameter[]>(
  read: Reader<T, Parameters>,
  ...parameters: Parameters
): T | undefined {
  const [first] = useState(() => read);
  if (first !== read) throw new Error("useData: declare the reader outside the component, and give it parameters");
  const [answer, setAnswer] = useState<{ readonly content: T }>();
  const [failure, setFailure] = useState<{ readonly error: unknown }>();
  /** What the answer is of. */
  const held = useRef<{ readonly data: Database; readonly changes: number; readonly given: string }>(undefined);
  const given = JSON.stringify(parameters);

  useEffect(() => {
    let onScreen = true;
    let stop = () => {};
    let reading = false;

    async function follow() {
      const data = await database();
      if (!onScreen) return;
      const readAgain = async () => {
        if (reading) return; // it looks for a change when it ends
        reading = true;
        try {
          while (onScreen) {
            const changes = data.changes.get();
            const { current } = held;
            if (current?.data === data && current.changes === changes && current.given === given) return;
            const [content, error] = await read(data, ...(JSON.parse(given) as Parameters)).then(
              (value) => [value, null] as const,
              (reason: unknown) => [null, { error: reason }] as const,
            );
            // Late, or read partly before a change and partly after: neither the answer nor the error is right.
            if (!onScreen || data.changes.get() !== changes) continue;
            if (error) return setFailure(error);
            held.current = { data, changes, given };
            setAnswer({ content: content as T });
          }
        } finally {
          reading = false;
        }
      };
      stop = data.changes.subscribe(() => void readAgain());
      await readAgain();
    }

    follow().catch((error: unknown) => onScreen && setFailure({ error }));
    return () => {
      onScreen = false;
      stop();
    };
  }, [read, given]);

  if (failure) throw failure.error;
  return answer?.content;
}
