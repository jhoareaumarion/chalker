// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it } from "vitest";
import { RecordForm } from "../../src/screens/prs/RecordForm";

it("keeps what was typed and says so when the record cannot be written", async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const page = document.body.appendChild(document.createElement("div"));
  const root = createRoot(page);
  await act(async () =>
    root.render(
      <RecordForm
        title="Enregistrer un max"
        today="2026-12-24"
        initial={{ reps: 1, load: "97,5", date: "2026-12-24", note: "Barre du fond" }}
        lift={() => null}
        submit="Enregistrer le max"
        onSubmit={() => Promise.reject(new Error("disk full"))}
      />,
    ),
  );

  await act(async () => page.querySelector("form")?.requestSubmit());

  expect(page.querySelector('[role="alert"]')?.textContent).toContain("Erreur inattendue");
  expect(page.querySelector("textarea")?.value).toBe("Barre du fond");
  expect(page.querySelector<HTMLInputElement>('input[inputmode="decimal"]')?.value).toBe("97,5");
  expect(page.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(false);
  await act(async () => root.unmount());
});
