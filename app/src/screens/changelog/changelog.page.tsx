import { type ChangelogSource, changelogSource } from "../../changelog/source";
import { BackTitle } from "../../components/BackTitle";
import { BulletList } from "../../components/BulletList";
import { Card } from "../../components/Card";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { type ChangelogEntry, type ChangelogPage, changelogByPage, changelogOf } from "../../rules/changelog";
import { frenchDay } from "../../rules/french";
import { changelogTexts as texts } from "./words";

const day = (date: string) => frenchDay(date, "d MMMM yyyy");
const counted = (count: number, one: "Entries.One" | "Versions.One", many: "Entries.Many" | "Versions.Many") =>
  texts(count === 1 ? one : many, String(count));
const entries = (count: number) => counted(count, "Entries.One", "Entries.Many");

/** One card per page (ADR 0050): the entries as a list, each with its version when the block holds several. */
function Pages({ pages, heading: Heading, versioned }: PagesProps) {
  return (
    <div className="stack-sm">
      {pages.map((group) => (
        <Card key={group.page} gap="sm">
          <Heading className="eyebrow">{group.page}</Heading>
          <BulletList>
            {group.items.map((item) => (
              <li key={`${item.version} ${item.text}`}>
                {item.text}
                {item.alsoPage && (
                  <>
                    {" "}
                    <span className="muted small nowrap">{texts("Also", item.alsoPage)}</span>
                  </>
                )}
                {versioned && (
                  <>
                    {" "}
                    <span className="muted small nowrap">{`· ${item.version}`}</span>
                  </>
                )}
              </li>
            ))}
          </BulletList>
        </Card>
      ))}
    </div>
  );
}

interface PagesProps {
  pages: readonly ChangelogPage[];
  heading: "h3" | "h4";
  versioned: boolean;
}

/** The versions of the app, newest first, the first one open. */
function AppVersions({ versions }: { versions: readonly ChangelogEntry[] }) {
  return [...new Set(versions.map((entry) => entry.version))].map((version, at) => {
    const of = versions.filter((entry) => entry.version === version);
    return (
      <details key={version} className="stack-sm" open={at === 0}>
        <summary className="btn btn-block">
          <span>
            <strong>{texts("Delivery.Version", version)}</strong>
            <br />
            <span className="small">{texts("Delivery.Untitled", day(of[0]?.date ?? ""), entries(of.length))}</span>
          </span>
        </summary>
        <Pages pages={changelogByPage(of)} heading="h3" versioned={false} />
      </details>
    );
  });
}

/** The history of the site, as its page /changelog shows it. */
function SiteHistory({ site }: { site: ChangelogSource["site"] }) {
  const view = changelogOf(site.entries, site.minors);
  return (
    <>
      {view.since && (
        <section className="stack-sm" aria-labelledby="h-since">
          <h3 id="h-since">{texts("Since", view.since.after)}</h3>
          <Pages pages={view.since.pages} heading="h4" versioned />
        </section>
      )}
      {view.deliveries.length > 0 && (
        <section className="stack-sm" aria-labelledby="h-deliveries">
          <h3 id="h-deliveries">{texts("Deliveries")}</h3>
          {view.deliveries.map(({ minor, count, pages, name }, at) => (
            <details key={minor.version} className="stack-sm" open={at === 0}>
              <summary className="btn btn-block">
                <span>
                  <strong>{minor.title ?? texts("Delivery.Version", name)}</strong>
                  <br />
                  <span className="small">
                    {minor.title
                      ? texts("Delivery.Titled", name, day(minor.date), entries(count))
                      : texts("Delivery.Untitled", day(minor.date), entries(count))}
                  </span>
                </span>
              </summary>
              <Pages pages={pages} heading="h4" versioned={false} />
            </details>
          ))}
        </section>
      )}
      {view.days.length > 0 && (
        <section className="stack-sm" aria-labelledby="h-old">
          <h3 id="h-old">{texts("Previous")}</h3>
          {view.days.map((group) => (
            <details key={group.date} className="stack-sm">
              <summary className="btn btn-block">
                {`${day(group.date)} · ${counted(group.versions, "Versions.One", "Versions.Many")}`}
              </summary>
              <Pages pages={group.pages} heading="h4" versioned />
            </details>
          ))}
        </section>
      )}
    </>
  );
}

/** « Nouveautés » (#1113): the versions of the app, then the history of the site. */
export function Changelog({ source }: { source: ChangelogSource }) {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Title")} />
      {source.installed && <p className="muted small">{texts("Installed", source.installed)}</p>}
      {source.versions.length > 0 && (
        <section className="stack-sm" aria-labelledby="h-app">
          <h2 id="h-app">{texts("App")}</h2>
          <AppVersions versions={source.versions} />
        </section>
      )}
      <section className="stack" aria-labelledby="h-site">
        <h2 id="h-site">{texts("Site")}</h2>
        <SiteHistory site={source.site} />
      </section>
    </div>
  );
}

function ChangelogScreen() {
  return <Changelog source={changelogSource} />;
}

export default page("/changelog", ChangelogScreen);
