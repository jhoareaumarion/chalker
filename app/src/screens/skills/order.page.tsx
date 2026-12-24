import { useLayoutEffect, useRef } from "react";
import { catalogues } from "../../catalogues";
import { BackTitle } from "../../components/BackTitle";
import { IconButton } from "../../components/IconButton";
import { LinkButton } from "../../components/LinkButton";
import { List } from "../../components/List";
import { type Skillset, skillsetClass } from "../../components/skillset";
import { theAthlete } from "../../data/shared";
import { moveSkillset } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { athleteInMyOrder } from "../../rules/athlete";
import { database } from "../../storage/storage";
import { skillsetName } from "../../texts/texts";
import { useAction } from "../prs/useAction";
import { skillPageTexts as texts } from "./texts";

// Order.cshtml: the order of the skillsets, changed one step at a time.

function Order() {
  const athlete = useData(theAthlete);
  const { run } = useAction();
  const skillsets = athlete && athleteInMyOrder(athlete, catalogues.skills.skillsets);
  const order = skillsets?.map(({ key }) => key).join();
  /** The arrow that was pressed: a row that moves may lose the focus of the keyboard. */
  const pressed = useRef<HTMLButtonElement | null>(null);
  useLayoutEffect(() => {
    if (order) pressed.current?.focus();
    pressed.current = null;
  }, [order]);
  const move = (key: string, step: number) => {
    pressed.current = document.activeElement as HTMLButtonElement;
    run(async () => moveSkillset(await database(), key, step));
  };
  return (
    <div className="stack-lg">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Order.Title")} />
        <p className="muted">{texts("Order.Hint")}</p>
      </div>
      {skillsets && (
        <List ordered>
          {skillsets.map(({ key }, at) => {
            const name = skillsetName(key);
            return (
              <li key={key} className={skillsetClass(key as Skillset)}>
                <div className="row">
                  <span className="row-main">{name}</span>
                  <IconButton
                    icon="i-up"
                    name={texts("Order.Up", name)}
                    inactive={at === 0}
                    onClick={() => move(key, -1)}
                  />
                  <IconButton
                    icon="i-down"
                    name={texts("Order.Down", name)}
                    inactive={at === skillsets.length - 1}
                    onClick={() => move(key, 1)}
                  />
                </div>
              </li>
            );
          })}
        </List>
      )}
      <LinkButton look="primary" block href="#/">
        {texts("Order.Done")}
      </LinkButton>
    </div>
  );
}

export default page("/skills/order", Order);
