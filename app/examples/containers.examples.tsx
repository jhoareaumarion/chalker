import withings from "../../docs/ui-design/mockups/assets/withings.png";
import { AppIcon } from "../src/components/AppIcon";
import { AppTile } from "../src/components/AppTile";
import { BackTitle } from "../src/components/BackTitle";
import { BulletList } from "../src/components/BulletList";
import { Card } from "../src/components/Card";
import { CardLink } from "../src/components/CardLink";
import { DefinitionList } from "../src/components/DefinitionList";
import { EmptyState } from "../src/components/EmptyState";
import { EvidenceCard } from "../src/components/EvidenceCard";
import { EvidenceGrades } from "../src/components/EvidenceGrades";
import { LinkButton } from "../src/components/LinkButton";
import { List } from "../src/components/List";
import { Pagination } from "../src/components/Pagination";
import { Row } from "../src/components/Row";
import { SkillBadge } from "../src/components/SkillBadge";
import { SkillStateText } from "../src/components/SkillStateText";
import { StretchedLink } from "../src/components/StretchedLink";
import { Fact } from "../src/screens/bookings/Fact";
import type { Examples } from "./example";

export default {
  specimen: "containers",
  examples: [
    {
      section: "s-card",
      render: () => (
        <>
          <Card gap="sm" labelledBy="c-notes">
            <h2 id="c-notes" className="eyebrow">
              Notes
            </h2>
            <p className="prewrap">
              {"Peu dormi mais bonnes sensations.\nÉpaule gauche un peu raide sur les thrusters."}
            </p>
          </Card>
          <Card flat>
            <p className="muted">{"Fin de branche\u00a0: aucun skill ne dépend de celui-ci."}</p>
          </Card>
          <ul className="stack-sm">
            <CardLink gap="sm">
              <p className="eyebrow">mar. 1 déc. 2026</p>
              <h3 className="item-title">
                <StretchedLink href="#s-card">Open gym</StretchedLink>
              </h3>
              <p className="muted small">Toute la carte est le lien.</p>
            </CardLink>
          </ul>
        </>
      ),
    },
    {
      section: "s-list",
      render: () => (
        <List>
          <Row href="#s-list" title="Clean" />
          <Row href="#s-list" title="Single-arm dumbbell overhead walking lunge with a deliberately long name" />
          <Row
            href="#s-list"
            start={<SkillBadge state="achieved" />}
            title="Ring row"
            note="depuis le 10 sept. 2025"
            end={<SkillStateText state="achieved" />}
          />
          <Row
            href="#s-list"
            locked
            start={<SkillBadge state="locked" />}
            title="Strict ring muscle-up"
            end={<SkillStateText state="locked" />}
          />
          <Row title="Une ligne qui n'est pas un lien" end={<span className="num">21 nov. 2026</span>} />
        </List>
      ),
    },
    {
      section: "s-bullets",
      render: () => (
        <Card gap="sm">
          <h3 className="eyebrow">Séances</h3>
          <BulletList>
            <li>Calcul des charges du renfo proposé</li>
            <li>
              Tirage au dé d'un autre exercice <span className="muted small nowrap">· 0.131.3</span>
            </li>
          </BulletList>
        </Card>
      ),
    },
    {
      section: "s-settings",
      without: { ".page-bare": "a class of the run's page, not a component" },
      render: () => (
        <>
          <BackTitle href="#s-settings" backName="Retour au profil" title="Fuseau horaire" />
          <List>
            <Row href="#s-settings" title="Séance" note="Compte à rebours 3 s · barre 20 kg · repos 2 min" />
            <Row href="#s-settings" title="Fuseau horaire" note="America/Argentina/ComodRivadavia" />
          </List>
          <List>
            <Row
              href="#s-settings"
              start={<AppIcon src={withings} />}
              title="Withings"
              note="Poids et composition corporelle"
              end={<span className="btn btn-sm">Connecter</span>}
            />
          </List>
          <ul className="app-tiles">
            <AppTile
              name="Withings"
              brings="Poids et composition corporelle"
              logo={withings}
              status={{ is: "connect", href: "#s-settings", text: "Connecter" }}
            />
            <AppTile name="Polar" brings="Montres et capteurs cardio" status={{ is: "soon" }} />
          </ul>
        </>
      ),
    },
    {
      section: "s-dl",
      render: () => (
        <DefinitionList
          items={[
            { term: "Intervalles", value: "10 × 60 s", num: true },
            { term: "Durée totale", value: "10:00", num: true },
            { term: "Charge", value: "60 kg", num: true },
            { term: "Membre depuis", value: "5 septembre 2025" },
          ]}
        />
      ),
    },
    {
      section: "s-facts",
      render: () => (
        <ul className="card facts">
          <Fact icon="i-down" title="Installe-la">
            depuis Google Play, avec le compte Google que tu as donné à la personne qui gère Chalker.
          </Fact>
          <Fact icon="i-sessions" title="Ouvre-la">
            et commence un nouveau carnet.
          </Fact>
        </ul>
      ),
    },
    {
      section: "s-empty",
      render: () => (
        <>
          <EmptyState picture="i-sessions" title="Aucune séance pour l'instant">
            <p>Tes séances apparaîtront ici, la plus récente en premier.</p>
            <LinkButton look="primary" block icon="i-plus" href="#s-empty">
              Nouvelle séance
            </LinkButton>
          </EmptyState>
          <EmptyState picture="i-search" title="Aucun lift trouvé">
            <p>
              {
                "Aucun lift du catalogue ne contient «\u00a0zercher\u00a0». Vérifie l'orthographe ou ajoute-le ci-dessous."
              }
            </p>
          </EmptyState>
          <EmptyState picture="brand" title="Bienvenue sur Chalker" screen>
            <p>
              {
                "Écran de premier accès\u00a0: le bloc est centré dans l'espace visible (ici, la hauteur de l'écran moins la page)."
              }
            </p>
          </EmptyState>
        </>
      ),
    },
    {
      section: "s-page",
      render: () => (
        <>
          <Pagination position="Séances 1 à 20 sur 47" next={{ href: "#s-page", text: "Afficher les 20 suivantes" }} />
          <Pagination position="Séances 41 à 47 sur 47" />
        </>
      ),
    },
    {
      section: "s-evidence",
      render: () => (
        <>
          <EvidenceGrades
            grades={[{ name: "Déduction anatomique", meaning: "Déduit des muscles et du geste. Le plus fréquent." }]}
          />
          <EvidenceCard
            open
            skill="Ring row"
            links={[
              { movement: "DB Row", detail: "Principal · Déduction anatomique" },
              { movement: "Bicep curl", detail: "Secondaire · Électromyographie (EMG)" },
            ]}
          />
        </>
      ),
    },
  ],
} satisfies Examples;
