import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { FigurePictogram } from "../../components/FigurePictogram";
import { Pick } from "../../components/Pick";
import { Picks } from "../../components/Picks";
import type { Skillset } from "../../components/skillset";
import { START_SKILLS } from "../../data/start";
import { BACK } from "../../navigation";
import { skillCatalogueGet } from "../../rules/skill-catalogue";
import { startTexts as texts } from "./words";

/** The landmarks to tick. */
export function Skills({
  ticked,
  onChange,
  onDone,
}: {
  ticked: readonly string[];
  onChange: (ticked: readonly string[]) => void;
  onDone: () => void;
}) {
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Level.Skills")} />
        <p>{texts("Skills.Text")}</p>
      </div>
      <Picks look="movements">
        {START_SKILLS.map((key) => {
          const { name, skillset } = skillCatalogueGet(catalogues.skills, key);
          return (
            <Pick
              key={key}
              name={name}
              skillset={skillset as Skillset}
              picture={<FigurePictogram movement={name} />}
              checked={ticked.includes(key)}
              onChange={(on) => onChange(on ? [...ticked, key] : ticked.filter((other) => other !== key))}
            />
          );
        })}
      </Picks>
      <ActionBar>
        <Button look="primary" icon="i-check" onClick={onDone}>
          {texts("Done")}
        </Button>
      </ActionBar>
    </div>
  );
}
