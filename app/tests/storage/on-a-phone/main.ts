import "../../backup/backup.test";
import "../../site-copy/copy.test";
import "../../switch/place.test";
import "../erase.test";
import "../open.test";
import "../storage.test";
import "../../data/speed.test";
import { tests } from "./vitest";

// Runs the tests of the storage, of the backups, of the copy from the site and of the passage to the app, then the measures, one after the other and
// writes what they gave, in the page and in its title.

const list = document.querySelector("ul");
const heading = document.querySelector("h1");
let failed = 0;
for (const { name, run } of tests) {
  const start = performance.now();
  const problem = await run().then(
    () => "",
    (error: unknown) => String(error),
  );
  if (problem) failed++;
  const line = document.createElement("li");
  line.textContent = `${problem ? "FAILED" : "ok"} ${name} (${Math.round(performance.now() - start)} ms) ${problem}`;
  list?.append(line);
}
document.title = `${tests.length} tests, ${failed} failed`;
if (heading) heading.textContent = document.title;
