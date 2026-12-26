import type { IconName } from "../../components/Icon";
import type { Brand } from "../../connections/connections";
import type { Day } from "../../rules/days";
import type { ConnectedApp } from "./apps";
import { brandText, brandWords, localOf, shortDay, texts } from "./words";

/** What Accueil says of the apps, and what its button does. */
export interface AppsNotice {
  readonly brands: readonly Brand[];
  /** Nothing went wrong after a restore: "info". */
  readonly kind: "warn" | "info";
  readonly icon: IconName;
  readonly title: string;
  readonly note: string;
  readonly button: string;
  /** For a screen reader, when the text of the button does not name the brand. */
  readonly buttonName?: string;
  /** The page that the button opens; null to read again. */
  readonly opens: string | null;
}

/** « Rien n’arrive depuis le 16 déc. 2026. Reconnecte Polar avant le 13 janv. 2027 pour ne pas perdre de nuits. » */
export function lostText(app: ConnectedApp, today: Day): string {
  const since = app.readAt === null ? [] : [texts("Lost.Since", shortDay(localOf(app.readAt).day))];
  return [...since, reconnectText(app, today)].join(" ");
}

/** Before when to connect again, where there is a day for it that has not passed. */
export const reconnectText = ({ brand, limit }: ConnectedApp, today: Day): string =>
  limit && today < limit.before
    ? brandText(brand, "Reconnect.Before", shortDay(limit.before))
    : brandText(brand, "Reconnect");

/**
 * What only the athlete can repair, and what will be lost soon (5, 6a, 7b and 9d of connecter-appli-ecrans.html).
 * `signInSaid`: the notice of the backups already asks to sign in.
 */
export function appsNotices(apps: readonly ConnectedApp[], today: Day, signInSaid: boolean): readonly AppsNotice[] {
  const notices = apps.flatMap((app): AppsNotice[] => {
    const { brand, status, limit, readAt, run } = app;
    const { name } = brandWords[brand];
    const page = `/profile/apps/${brand}`;
    if (status === "lost") {
      return [
        {
          brands: [brand],
          kind: "warn",
          icon: "i-warn",
          title: texts("Home.Lost", name),
          note: lostText(app, today),
          button: texts("Reconnect"),
          buttonName: texts("Reconnect.Name", name),
          opens: `${page}/connect`,
        },
      ];
    }
    if (status === "paused") {
      if (signInSaid) return [];
      return [
        {
          brands: [brand],
          kind: "warn",
          icon: "i-warn",
          title: texts("Paused.Title", name),
          note: brandText(brand, "Paused"),
          button: texts("SignIn"),
          opens: page,
        },
      ];
    }
    const cut = run.ended?.cut;
    if (status !== "connected" || run.running || !limit || !readAt || today < limit.warnOn) return [];
    if (cut !== "offline" && cut !== "unavailable") return [];
    return [
      {
        brands: [brand],
        kind: "warn",
        icon: cut === "offline" ? "i-offline" : "i-warn",
        title: brandText(brand, "Limit"),
        note: brandText(brand, `Limit.${cut}`, shortDay(localOf(readAt).day), shortDay(limit.before)),
        button: texts("Home.Retry"),
        opens: null,
      },
    ];
  });
  const [first, second] = apps.filter(({ status }) => status === "again").map(({ brand }) => brand);
  if (!first) return notices;
  const again = { kind: "info", icon: "i-info", note: texts("Home.Again.Note") } as const;
  const { name } = brandWords[first];
  return [
    ...notices,
    second
      ? {
          ...again,
          brands: [first, second],
          title: texts("Home.Again.Both", name, brandWords[second].name),
          button: texts("Home.InProfile"),
          opens: "/profile",
        }
      : {
          ...again,
          brands: [first],
          title: texts("Home.Again", name),
          button: texts("Reconnect"),
          buttonName: texts("Reconnect.Name", name),
          opens: `/profile/apps/${first}/connect`,
        },
  ];
}
