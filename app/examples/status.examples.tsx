import { Alert } from "../src/components/Alert";
import { Count } from "../src/components/Count";
import { MaxTag } from "../src/components/MaxTag";
import { ProgressBar } from "../src/components/ProgressBar";
import { RecordTag } from "../src/components/RecordTag";
import { Score } from "../src/components/Score";
import { SkillLegend } from "../src/components/SkillLegend";
import { SkillStateText } from "../src/components/SkillStateText";
import { Tag } from "../src/components/Tag";
import type { Examples } from "./example";

export default {
  specimen: "status",
  examples: [
    {
      section: "s-tags",
      render: () => (
        <>
          <p>
            <Tag>Force</Tag> <Tag>EMOM 10:00</Tag> <Tag>For Time · cap 15:00</Tag> <Tag>AMRAP 12:00</Tag>{" "}
            <Tag>Libre</Tag>
          </p>
          <p>
            <RecordTag current /> <RecordTag current={false} />
          </p>
          <p>
            <MaxTag from="pr" load={"60\u00a0kg"} /> <MaxTag from="estimate" load={"67,5\u00a0kg"} />{" "}
            <MaxTag from="start" load={"35\u00a0kg"} />
          </p>
          <p>
            <Tag look="error">À corriger</Tag>
          </p>
          <p>
            <Tag>Neutre</Tag>
          </p>
        </>
      ),
    },
    {
      section: "s-alerts",
      render: () => (
        <>
          <Alert>
            {
              "Du plus lourd au plus léger. «\u00a0Ancien PR\u00a0»\u00a0: le record était ton PR le jour où tu l'as fait."
            }
          </Alert>
          <Alert kind="success" role="status" title="Zercher squat a été ajouté au catalogue.">
            <p>
              Tout le groupe peut maintenant le choisir.{" "}
              <span className="muted">{"Texte secondaire dans une alerte\u00a0: même encre que le texte."}</span>
            </p>
          </Alert>
          <Alert kind="warn">
            {
              "La suppression est définitive\u00a0: la séance et ses 5 parties ne pourront pas être récupérées. Tes PRs ne changent pas."
            }
          </Alert>
          <Alert kind="warn" icon="i-lock">
            {"Il te manque 2 prérequis. Tu peux quand même marquer ce skill\u00a0: une confirmation te sera demandée."}
          </Alert>
          <Alert kind="error" role="alert" title={"Le max n'a pas été enregistré\u00a0: 2 points à corriger"}>
            <ul>
              <li>
                <a href="#s-alerts">{"Charge\u00a0: elle doit être supérieure à 0 et ne pas dépasser 500 kg"}</a>
              </li>
              <li>
                <a href="#s-alerts">{"Date\u00a0: la date ne peut pas être dans le futur"}</a>
              </li>
            </ul>
          </Alert>
          <Alert kind="pr" role="status" title={"Nouveau PR\u202f!"}>
            <Score unit="kg">3RM · 97,5</Score>
            <p>
              <strong>+2,5 kg</strong> par rapport à ton ancien PR (95 kg, 2 oct. 2026).
            </p>
          </Alert>
          <Alert kind="pr" role="status" title={"Nouveau PR\u202f!"}>
            <Score unit="kg">1RM · 60</Score>
            <p>C'est ton premier 1RM enregistré sur ce lift.</p>
          </Alert>
          <Alert role="status" title={"Record enregistré\u00a0: 5RM à 85 kg."}>
            <p>Ce n'est pas ton PR actuel, qui reste à 87,5 kg (18 sept. 2026).</p>
          </Alert>
        </>
      ),
    },
    {
      section: "s-states",
      render: () => (
        <>
          <SkillLegend />
          <p>
            <SkillStateText state="achieved" /> <SkillStateText state="available" /> <SkillStateText state="locked" />
          </p>
        </>
      ),
    },
    {
      section: "s-progress",
      without: { ":scope > :nth-child(2)": "the site does not use .count-xl" },
      render: () => (
        <>
          <div className="stack-sm">
            <p>
              <Count>0/6</Count>
            </p>
            <ProgressBar value={0} max={6} name={"Tirage\u00a0: 0 skill acquis sur 6"} />
          </div>
          <div className="stack-sm">
            <p>
              <Count>2/2</Count>
            </p>
            <ProgressBar value={2} max={2} name={"Gainage\u00a0: 2 skills acquis sur 2"} />
          </div>
        </>
      ),
    },
  ],
} satisfies Examples;
