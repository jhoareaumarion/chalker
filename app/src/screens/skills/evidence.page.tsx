import { useId } from "react";
import { catalogues } from "../../catalogues";
import { EvidenceCard } from "../../components/EvidenceCard";
import { EvidenceGrades } from "../../components/EvidenceGrades";
import { Icon } from "../../components/Icon";
import { page } from "../../page";
import type { Skill, SkillSupport } from "../../rules/skill-catalogue";
import { skillsetName } from "../../texts/texts";
import { skillPageTexts as texts } from "./texts";

const grades = ["Training", "WeakTraining", "Emg", "Coaching", "Inference"];

const capital = (word: string) => word.slice(0, 1).toUpperCase() + word.slice(1);

const linkOf = (fallback: boolean) => (link: SkillSupport) => ({
  movement: link.movement,
  detail: [
    texts(`Evidence.Level.${capital(link.level)}`),
    texts(`Evidence.Grade.${capital(link.evidence)}`),
    ...(fallback ? [texts("Evidence.Fallback")] : []),
  ].join(" · "),
});

const linksOf = (skill: Skill) => [...skill.supportedBy.map(linkOf(false)), ...skill.fallbacks.map(linkOf(true))];

/** Evidence.cshtml: what the suggestions rest on, from the catalogue alone. */
function Evidence() {
  const gradesId = useId();
  const skillsId = useId();
  const musclesId = useId();
  const { skillsets } = catalogues.skills;
  return (
    <div className="stack-lg">
      <div className="stack-sm">
        <a className="text-link" href="#/skills">
          <Icon name="i-back" small /> {texts("Evidence.Back")}
        </a>
        <h1>{texts("Evidence.Title")}</h1>
        <p>{texts("Evidence.Intro")}</p>
      </div>
      <section className="stack" aria-labelledby={gradesId}>
        <h2 id={gradesId}>{texts("Evidence.Grades")}</h2>
        <p className="card card-flat">
          <Icon name="i-info" small /> {texts("Evidence.Inferred")}
        </p>
        <EvidenceGrades
          grades={grades.map((grade) => ({
            name: texts(`Evidence.Grade.${grade}`),
            meaning: texts(`Evidence.Grade.${grade}.Text`),
          }))}
        />
      </section>
      <section className="stack" aria-labelledby={skillsId}>
        <h2 id={skillsId}>{texts("Evidence.Skills")}</h2>
        <p className="hint">{texts("Evidence.Skills.Hint")}</p>
        {skillsets.map(({ key, skills }) => (
          <div key={key} className="stack">
            <h3 className="eyebrow">{skillsetName(key)}</h3>
            {skills
              .filter((skill) => skill.supportedBy.length > 0)
              .map((skill) => (
                <EvidenceCard
                  key={skill.key}
                  skill={skill.name}
                  links={linksOf(skill)}
                  open={skill === skillsets[0]?.skills[0]}
                />
              ))}
          </div>
        ))}
      </section>
      <section className="stack" aria-labelledby={musclesId}>
        <h2 id={musclesId}>{texts("Evidence.Muscles")}</h2>
        <p>{texts("Evidence.Muscles.Factors")}</p>
        <p>{texts("Evidence.Muscles.HardSets")}</p>
        <p className="card card-flat">
          <Icon name="i-info" small /> {texts("Evidence.Muscles.NoEvidence")}
        </p>
        <a className="text-link" href="#/muscles">
          {texts("Evidence.Muscles.Link")} <Icon name="i-chevron" small />
        </a>
      </section>
    </div>
  );
}

export default page("/skills/evidence", Evidence);
