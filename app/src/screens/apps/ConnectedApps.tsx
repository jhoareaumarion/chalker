import { useState } from "react";
import { peppy } from "../../bookings/automatically";
import { useToday } from "../../clock";
import { AppIcon } from "../../components/AppIcon";
import { Card } from "../../components/Card";
import { Icon } from "../../components/Icon";
import { IconButton } from "../../components/IconButton";
import { IconLink } from "../../components/IconLink";
import { LinkButton } from "../../components/LinkButton";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { Tag } from "../../components/Tag";
import { useStore } from "../../store";
import { PeppyRow } from "../bookings/PeppyRow";
import { type ConnectedApp, useConnectedApps } from "./apps";
import { DisconnectQuestion } from "./DisconnectQuestion";
import { brandWords, rowText, texts } from "./words";

/** The second line of its row. */
function State({ app: { status, run, readAt } }: { app: ConnectedApp }) {
  const today = useToday();
  if (status === "lost") return <Tag look="warn">{texts("Row.Lost")}</Tag>;
  if (status === "again")
    return (
      <Tag>
        <Icon name="i-info" small /> {texts("Row.Again")}
      </Tag>
    );
  if (status === "paused") return texts("Row.Paused");
  if (run.ended?.cut === "nothing" || run.ended?.cut === "partial")
    return <Tag look="warn">{texts("Row.Partial")}</Tag>;
  return rowText(readAt, today);
}

/**
 * « Applis et appareils » of Profil: the only way in to connect an app. Not there until the phone has said what is
 * connected, nor in a browser.
 */
export function ConnectedApps() {
  const apps = useConnectedApps();
  const [leaving, setLeaving] = useState<ConnectedApp | null>(null);
  const { connected } = useStore(peppy);
  if (!apps) return null;
  return (
    <section className="stack-sm" aria-labelledby="h-connections">
      <SectionHead
        id="h-connections"
        title={texts("Title")}
        link={<IconLink href="#/profile/apps" icon="i-chevron" name={texts("Add")} look="ghost" />}
      />
      {apps.length === 0 && !connected ? (
        <Card gap="sm">
          <p>{texts("None")}</p>
          <LinkButton block href="#/profile/apps">
            {texts("Add")}
          </LinkButton>
        </Card>
      ) : (
        <List>
          {connected && <PeppyRow />}
          {apps.map((app) => {
            const { name, logo } = brandWords[app.brand];
            return (
              <Row
                key={app.brand}
                href={`#/profile/apps/${app.brand}`}
                start={<AppIcon src={logo} />}
                title={name}
                note={<State app={app} />}
                action={
                  <IconButton
                    icon="i-x"
                    look="danger"
                    name={texts("Disconnect.Name", name)}
                    title={texts("Disconnect")}
                    onClick={() => setLeaving(app)}
                  />
                }
              />
            );
          })}
        </List>
      )}
      {leaving && <DisconnectQuestion app={leaving} onClose={() => setLeaving(null)} />}
    </section>
  );
}
