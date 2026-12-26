import type { Account } from "../account/homelab";
import type { AboutPhone } from "../account/phone";
import type { BackupState } from "../backup/phone";
import type { PeppyState } from "../bookings/peppy";
import type { Connections } from "../connections/connections";
import type { BrandRuns } from "../readings/automatic";
import type { ReminderState } from "../reminders/phone";

/**
 * The diagnosis of a report (#1134): technical facts, states and codes. It is given nothing of the logbook, no session,
 * load, note, measure or movement, and no name, identifier or token: only what is named here can be in it.
 */
export interface Facts {
  readonly about: AboutPhone;
  readonly userAgent: string;
  readonly screen: { readonly width: number; readonly height: number; readonly ratio: number; readonly dark: boolean };
  readonly language: string;
  readonly zone: string;
  /** The number of migrations of the database. */
  readonly database: number;
  readonly online: boolean;
  readonly account: Account["state"];
  readonly backups: Pick<BackupState, "on" | "late" | "failed">;
  readonly connections: Connections | null;
  readonly readings: BrandRuns;
  /** Nothing of its calendar: neither the classes nor when it was read. */
  readonly peppy: Pick<PeppyState, "connected" | "reading">;
  readonly reminders: ReminderState | null;
}

const yes = (value: boolean) => (value ? "oui" : "non");

/** The states, as the athlete reads them; a failure keeps its code. */
const accounts = { opening: "inconnu", "signed-in": "connecté", "signed-out": "déconnecté" } as const;
const brands = { none: "non connecté", connected: "connecté", paused: "en pause", lost: "connexion perdue" } as const;
const reminders = { on: "activés", off: "désactivés", denied: "refusés par Android" } as const;

export function diagnosisOf(facts: Facts): string {
  const { about, screen, backups, connections, readings, peppy } = facts;
  const webView = /Chrome\/([\d.]+)/.exec(facts.userAgent)?.[1] ?? "inconnue";
  const brand = (name: "polar" | "withings") => {
    const cut = readings[name].ended?.cut;
    return `${connections ? brands[connections[name]] : "inconnu"}${cut ? `, dernière lecture : ${cut}` : ""}`;
  };
  const peppyState = peppy.connected === null ? "inconnu" : brands[peppy.connected ? "connected" : "none"];
  // Only these two are failures: the codes are those of this list.
  const peppyFailed = peppy.reading === "refused" || peppy.reading === "missing" ? peppy.reading : null;
  return [
    `Appli : ${about.app}`,
    `Android : ${about.android}`,
    `Téléphone : ${about.model}`,
    `WebView : ${webView}`,
    `Écran : ${screen.width} × ${screen.height}, densité ${screen.ratio}, thème ${screen.dark ? "sombre" : "clair"}`,
    `Langue : ${facts.language}`,
    `Fuseau horaire : ${facts.zone}`,
    `Base de données : migration ${facts.database}`,
    `Réseau : ${yes(facts.online)}`,
    `Compte Chalker : ${accounts[facts.account]}`,
    `Sauvegardes : ${backups.on ? "activées" : "désactivées"}, en retard : ${yes(backups.late)}, dernier échec : ${backups.failed ?? "aucun"}`,
    `Polar : ${brand("polar")}`,
    `Withings : ${brand("withings")}`,
    `Peppy : ${peppyState}${peppyFailed ? `, dernière lecture : ${peppyFailed}` : ""}`,
    `Rappels : ${facts.reminders ? reminders[facts.reminders] : "inconnu"}`,
  ].join("\n");
}
