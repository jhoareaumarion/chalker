import { Activity, useLayoutEffect, useRef } from "react";
import { BackTitle } from "./components/BackTitle";
import { classes } from "./components/classes";
import { TopBar } from "./components/TopBar";
import "./design";
import "./app.css";
import { logbook } from "./logbook";
import { BACK, focusTitle, places, tabOf } from "./navigation";
import { PageFailure } from "./PageFailure";
import { pageAt } from "./pages";
import { NoScreen } from "./screens/NoScreen";
import { Opening } from "./storage/Opening";
import { storageProblem } from "./storage/problem";
import { StorageProblem } from "./storage/StorageProblem";
import { useStore } from "./store";
import { tabs } from "./tabs";
import { common } from "./texts/texts";

export function App() {
  const problem = useStore(storageProblem);
  const begun = useStore(logbook);
  if (problem) return <StorageProblem problem={problem} />;
  // Drawn before, Accueil would show for an instant to who has no logbook yet.
  return begun === null ? <Opening /> : <Frame tabs={begun} />;
}

/** The tabs, once there is a logbook, and the page on screen over the ones back leads to. */
function Frame({ tabs: begun }: { tabs: boolean }) {
  const open = useStore(places);
  const onScreen = open.at(-1);
  const shown = useRef(onScreen);
  useLayoutEffect(() => {
    if (!onScreen || shown.current === onScreen) return;
    shown.current = onScreen;
    scrollTo(0, onScreen.scroll);
    focusTitle();
  }, [onScreen]);
  const tab = tabOf(open);
  const alone = !begun || pageAt(onScreen?.address ?? "")?.alone === true;
  return (
    <>
      <a className="skip-link" href="#contenu">
        {common("SkipLink")}
      </a>
      {!alone && (
        <TopBar
          tabs={tabs.map(({ address, icon, text }) => ({ href: `#${address}`, icon, text, current: address === tab }))}
        />
      )}
      {/* The last one first: the stylesheet wants the page on screen right after the bar. The others have no class, so
          that what they hold changes nothing to it. */}
      {open.toReversed().map((place) => (
        <Activity key={place.key} mode={place === onScreen ? "visible" : "hidden"}>
          <main
            {...(place === onScreen && { id: "contenu", className: classes("page", alone && "page-bare page-alone") })}
          >
            <PageFailure address={place.address}>
              <Content address={place.address} />
            </PageFailure>
          </main>
        </Activity>
      ))}
    </>
  );
}

function Content({ address }: { address: string }) {
  const page = pageAt(address);
  if (page) return <page.Content {...page.slots} />;
  return (
    <div className="stack">
      <BackTitle href={BACK} title={common("App.Name")} />
      <NoScreen icon="i-info" />
    </div>
  );
}
