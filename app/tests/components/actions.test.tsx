import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { Button } from "../../src/components/Button";
import { IconButton } from "../../src/components/IconButton";
import { LinkButton } from "../../src/components/LinkButton";

it("does not send a form unless it is asked to", () => {
  expect(renderToStaticMarkup(<Button>{"Ajouter"}</Button>)).toContain('type="button"');
});

it("cannot be pressed again while it is busy, and says so", () => {
  const markup = renderToStaticMarkup(<Button busy>{"Enregistrer"}</Button>);

  expect(markup).toContain('aria-busy="true"');
  expect(markup).toContain("disabled");
});

it("is an unavailable link without an address", () => {
  const markup = renderToStaticMarkup(<LinkButton>{"Suivantes"}</LinkButton>);

  expect(markup).toBe('<a class="btn" role="link" aria-disabled="true">Suivantes</a>');
});

it("names a button that has an icon alone", () => {
  expect(renderToStaticMarkup(<IconButton icon="i-up" name="Monter la partie 2" />)).toContain(
    'aria-label="Monter la partie 2"',
  );
});

it("keeps the focus on a button that has nothing to do for now", () => {
  const markup = renderToStaticMarkup(<IconButton icon="i-back" name="Précédent" inactive />);

  expect(markup).toContain('aria-disabled="true"');
  expect(markup).not.toContain(' disabled=""');
});
