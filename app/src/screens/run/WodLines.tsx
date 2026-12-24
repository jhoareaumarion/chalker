import { Fragment } from "react";
import { BulletList } from "../../components/BulletList";
import { PartHeading } from "../../components/PartHeading";
import { runWodLines } from "../../rules/run-text";
import type { SessionPart } from "../../rules/session";
import { sessionPartViewOf } from "../../rules/session-part-view";
import { sessionRunIsWod } from "../../rules/session-run";
import type { OpenRun } from "../../run/openRun";
import { runWords } from "../../run/words";
import { MarkedLine } from "../sessions/MarkedLine";

const NO_PRS: ReadonlySet<string> = new Set();

/** What the WOD being done asks, as the page of its session writes it: « 15 Wall ball – 9 kg ». */
export function WodLines({ run, part }: { run: OpenRun; part: SessionPart | undefined }) {
  if (!part || !sessionRunIsWod(part)) return null;
  const { written, groups } = sessionPartViewOf(runWords, part, run.source.movements, {}, NO_PRS, null);
  const label = runWodLines(runWords, part);
  if (written.length + groups.length === 0) return null;
  return (
    <section className="card stack-sm">
      {label !== null && <PartHeading>{label}</PartHeading>}
      {written.length > 0 && <Written lines={written} />}
      {groups.map(({ heading, written: words, lines }, at) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: two blocks may have the same heading.
        <Fragment key={at}>
          {heading !== null && <h2 className="label">{heading}</h2>}
          <BulletList>
            {words.map((line, i) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
              <li key={i}>{line}</li>
            ))}
            {lines.map(({ line }, i) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: a movement may come twice.
              <li key={`line ${i}`}>
                <MarkedLine line={line} />
              </li>
            ))}
          </BulletList>
        </Fragment>
      ))}
    </section>
  );
}

const Written = ({ lines }: { lines: readonly string[] }) => (
  <BulletList>
    {lines.map((line, i) => (
      // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
      <li key={i}>{line}</li>
    ))}
  </BulletList>
);
