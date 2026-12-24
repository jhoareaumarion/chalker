import type { Decimal } from "./decimal";
import { MOVEMENT_CATALOGUE_IMPLEMENT_NAMES } from "./movement-catalogue-rules";
import type { PlaceCatalogue, TrainingArea, TrainingPlace } from "./place-catalogue";
import { decimal, flag, InvalidCatalogueError, list, optional, readSeedFile, record, text } from "./seed-file";
import { trim } from "./strings";

// PlaceCatalogue.cs, the rest: the check of the seed and the search of an area.

/** The area with this key, if any: an unknown key counts as none. */
export const placeCatalogueFindArea = (catalogue: PlaceCatalogue, key: string | null): TrainingArea | null =>
  catalogue.all.flatMap((p) => p.areas).find((a) => a.key === key) ?? null;

/** « Box · Zone Force », or the name of the area alone when its place has one; null for an unknown key. */
export function trainingAreaNamed(catalogue: PlaceCatalogue, key: string | null): string | null {
  for (const { name, areas } of catalogue.all) {
    const area = areas.find((a) => a.key === key);
    if (area) return areas.length > 1 ? `${name} · ${area.name}` : area.name;
  }
  return null;
}

interface SeedArea {
  key: string | null;
  name: string | null;
  implements: string[] | null;
  maxBarbellKg: Decimal | null;
  noDrop: boolean | null;
}

interface SeedPlace {
  key: string | null;
  name: string | null;
  areas: SeedArea[] | null;
}

const fileReader = record<{ places: SeedPlace[] | null }>({
  places: optional(
    list(
      record<SeedPlace>({
        key: optional(text),
        name: optional(text),
        areas: optional(
          list(
            record<SeedArea>({
              key: optional(text),
              name: optional(text),
              implements: optional(list(text)),
              maxBarbellKg: optional(decimal),
              noDrop: optional(flag),
            }),
          ),
        ),
      }),
    ),
  ),
});

// `$` of C# also takes a line break at the end.
const SLUG = /^[a-z0-9]+(-[a-z0-9]+)*\n?$/;

/** Reads and validates the seed file. Throws `InvalidCatalogueError` listing every problem. */
export function placeCatalogueParse(json: string): PlaceCatalogue {
  const file = readSeedFile("place", json, fileReader);
  const errors: string[] = [];
  const places: TrainingPlace[] = [];
  const placeKeys = new Set<string>();
  const areaKeys = new Set<string>();

  function check(key: string | null, name: string | null, taken: Set<string>) {
    if (key === null || !SLUG.test(key)) errors.push(`'${key ?? ""}': a key is a lower-case slug.`);
    else if (taken.has(key)) errors.push(`'${key}': the key is listed twice.`);
    else taken.add(key);
    if (name === null || trim(name) === "") errors.push(`'${key ?? ""}': 'name' is required.`);
  }

  for (const place of file?.places ?? []) {
    check(place.key, place.name, placeKeys);
    const areas: TrainingArea[] = [];
    for (const area of place.areas ?? []) {
      check(area.key, area.name, areaKeys);
      const implementNames = area.implements ?? [];
      errors.push(
        ...implementNames
          .filter((i) => !MOVEMENT_CATALOGUE_IMPLEMENT_NAMES.includes(i))
          .map((i) => `'${area.key ?? ""}': unknown implement '${i}'.`),
      );
      if (area.maxBarbellKg !== null && !area.maxBarbellKg.greaterThan(0)) {
        errors.push(`'${area.key ?? ""}': 'maxBarbellKg' is above 0.`);
      }
      areas.push({
        key: area.key ?? "",
        name: area.name ?? "",
        implements: implementNames,
        maxBarbellKg: area.maxBarbellKg,
        noDrop: area.noDrop ?? false,
      });
    }
    if (areas.length === 0) errors.push(`'${place.key ?? ""}': a place has at least one area.`);
    places.push({ key: place.key ?? "", name: place.name ?? "", areas });
  }

  if (places.length === 0) errors.push("The file lists no place.");
  if (errors.length > 0) throw new InvalidCatalogueError("place", errors);
  return { all: places };
}
