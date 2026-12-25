import { store } from "../store";
import type { Brand, ConnectionProblem, Connections, ConnectionsPhone, ConnectResult, Withdrawal } from "./phone";

const problems: readonly string[] = [
  "offline",
  "unavailable",
  "signed-out",
  "not-member",
  "unknown-athlete",
  "paused",
  "lost",
  "not-connected",
] satisfies ConnectionProblem[];

/** Why a brand could not be read: "offline", "unavailable", "paused", "lost" or "not-connected". */
export class ConnectionError extends Error {
  override name = "ConnectionError";
  readonly problem: ConnectionProblem;
  constructor(problem: ConnectionProblem) {
    super(problem);
    this.problem = problem;
  }
}

/** "unavailable" also for a return that came too late, and when the brand or the relay does not answer as it should. */
export type ConnectEnd =
  { end: ConnectResult } | { end: "offline" | "unavailable" | "signed-out" | "not-member" | "unknown-athlete" };

/** What a brand answered, with any status. */
export interface BrandAnswer {
  status: number;
  body: string;
}

function known(code: unknown): ConnectionProblem {
  return typeof code === "string" && problems.includes(code) ? (code as ConnectionProblem) : "unavailable";
}

const problemOf = (error: unknown) => known((error as { code?: unknown } | undefined)?.code);

function endOf(problem: ConnectionProblem): ConnectEnd {
  // The others are those of a reading.
  return { end: problem === "paused" || problem === "lost" || problem === "not-connected" ? "unavailable" : problem };
}

export function brands(phone: ConnectionsPhone) {
  /** Null until the phone has said. */
  const connections = store<Connections | null>(null);
  const interrupted = store<(ConnectEnd & { brand: Brand }) | null>(null);
  const show = (all: Connections) => {
    const now = connections.get();
    if (now?.polar !== all.polar || now.withings !== all.withings) connections.set(all);
  };

  return {
    connections: { get: connections.get, subscribe: connections.subscribe },
    interrupted,

    async follow() {
      let told = false;
      await phone.addListener("changed", (all) => {
        told = true;
        show(all);
      });
      await phone.addListener("ended", ({ brand, result, problem }) =>
        interrupted.set({ brand, ...(result ? { end: result } : endOf(known(problem))) }),
      );
      const all = await phone.open();
      if (!told) show(all);
    },

    async connect(brand: Brand): Promise<ConnectEnd> {
      interrupted.set(null);
      try {
        return { end: (await phone.connect({ brand })).result };
      } catch (error) {
        return endOf(problemOf(error));
      }
    },

    async askBrand(brand: Brand, path: string, fields: Readonly<Record<string, string>> = {}): Promise<BrandAnswer> {
      try {
        const { status, body } = await phone.ask({ brand, path, fields });
        return { status, body };
      } catch (error) {
        throw new ConnectionError(problemOf(error));
      }
    },

    async disconnect(brand: Brand): Promise<Withdrawal> {
      return (await phone.disconnect({ brand })).withdrawal;
    },

    forget: () => phone.forget(),
  };
}
