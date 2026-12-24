import type { ComponentType } from "react";

/** What stands for each `:name` of an address: `{ id: string }` for « /sessions/:id ». */
export type Slots<Address extends string> = Address extends `${string}:${infer Name}/${infer Rest}`
  ? Record<Name, string> & Slots<Rest>
  : Address extends `${string}:${infer Name}`
    ? Record<Name, string>
    : unknown;

export interface Page {
  address: string;
  /** Without the tabs: a step to finish or to leave before anything else. */
  alone?: boolean;
  Content: ComponentType<Record<string, string>>;
}

/**
 * Registers a page of the app: the default export of a file `src/screens/**\/*.page.tsx`, and nothing else to change.
 *
 *     export default page("/sessions/:id", Session); // function Session({ id }: { id: string })
 */
export function page<const Address extends string>(
  address: Address,
  Content: ComponentType<Slots<Address>>,
  { alone = false } = {},
): Page {
  return { address, alone, Content: Content as ComponentType<Record<string, string>> };
}
