import { describe, expect, it } from "vitest";
import { reader } from "../../src/texts/texts";

describe("reader", () => {
  const text = reader({ Plain: "Séances", Slots: "{1} sur {0}" });

  it("gives a text and fills its slots", () => {
    expect(text("Plain")).toBe("Séances");
    expect(text("Slots", "47", "20")).toBe("20 sur 47");
  });

  it("refuses a slot without a value", () => {
    expect(() => text("Slots", "47")).toThrow("Slots");
  });
});

describe("resource files", () => {
  const files = import.meta.glob<Record<string, string>>("../../src/texts/*.json", { eager: true, import: "default" });

  it("are French, with no empty text", () => {
    expect(Object.keys(files)).not.toHaveLength(0);
    for (const [path, texts] of Object.entries(files)) {
      expect(path).toMatch(/\.fr\.json$/);
      for (const [key, value] of Object.entries(texts)) expect(value.trim(), `${path}, ${key}`).not.toBe("");
    }
  });
});
