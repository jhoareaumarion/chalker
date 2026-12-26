import { componentTexts } from "../texts/texts";
import { AppIcon } from "./AppIcon";
import { classes } from "./classes";
import { Icon, type IconName } from "./Icon";
import { StretchedLink } from "./StretchedLink";

export interface AppTileProps {
  name: string;
  /** What it brings: « Poids et composition corporelle ». */
  brings: string;
  /** The address of its logo; its first letter when it has none. */
  logo?: string;
  /**
   * "soon": not available yet. "connect": the whole tile leads to `href`, `text` is « Connecter ». "connected": `text`
   * is « Connecté », or another state with its `icon`, and `link` the text of the link to `href`, `name` what it says to
   * a screen reader.
   */
  status:
    | { is: "soon" }
    | { is: "connect"; href: string; text: string }
    | { is: "connected"; href: string; text: string; link: string; name?: string; icon?: IconName };
}

/** An application of the catalogue. An item of a <ul className="app-tiles">. */
export function AppTile({ name, brings, logo, status }: AppTileProps) {
  return (
    <li className={classes("app-tile card", status.is === "soon" ? "is-soon" : "card-link")}>
      <div className="app-tile-head">
        {logo ? (
          <AppIcon src={logo} />
        ) : (
          <span className="app-initial" aria-hidden="true">
            {name.slice(0, 1)}
          </span>
        )}
        <h3>{status.is === "connect" ? <StretchedLink href={status.href}>{name}</StretchedLink> : name}</h3>
      </div>
      <p className="muted small">{brings}</p>
      <div className="app-tile-foot">
        {status.is === "soon" && <span className="tag">{componentTexts("Soon")}</span>}
        {status.is === "connect" && <span className="btn btn-sm">{status.text}</span>}
        {status.is === "connected" && (
          <>
            <span className="tag">
              <Icon name={status.icon ?? "i-check"} /> {status.text}
            </span>
            <StretchedLink href={status.href} {...(status.name && { name: status.name })}>
              {status.link}
            </StretchedLink>
          </>
        )}
      </div>
    </li>
  );
}
