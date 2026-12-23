import { ActionBar } from "../src/components/ActionBar";
import { Alert } from "../src/components/Alert";
import { BackTitle } from "../src/components/BackTitle";
import { Button } from "../src/components/Button";
import { ButtonRow } from "../src/components/ButtonRow";
import { Card } from "../src/components/Card";
import { IconButton } from "../src/components/IconButton";
import { LinkButton } from "../src/components/LinkButton";
import { LinkTabs } from "../src/components/LinkTabs";
import { TextLink } from "../src/components/TextLink";
import type { Examples } from "./example";

export default {
  specimen: "actions",
  leftOut: { "s-dialog": "drawn with the controls, in the next pull request" },
  examples: [
    {
      section: "s-actionbar",
      frame: "confirm",
      without: {
        ".skip-link, .topbar": "the navigation of the app is its own issue, #1072",
      },
      render: () => (
        <main className="page">
          <form className="stack-lg">
            <BackTitle href="#s-actionbar" title={"Supprimer cette séance\u202f?"} />
            <Card gap="sm">
              <p className="eyebrow">Jeudi 3 décembre 2026</p>
              <p className="item-title">WOD du jeudi</p>
              <p className="muted">{"5 parties\u00a0: Force, EMOM, For Time, AMRAP, Libre"}</p>
            </Card>
            <Alert kind="warn">
              {
                "La suppression est définitive\u00a0: la séance et ses 5 parties ne pourront pas être récupérées. Tes PRs ne changent pas."
              }
            </Alert>
            <ActionBar>
              <LinkButton look="ghost" href="#s-actionbar">
                Annuler
              </LinkButton>
              <Button type="submit" look="danger-solid" icon="i-trash">
                Supprimer
              </Button>
            </ActionBar>
          </form>
        </main>
      ),
    },
    {
      section: "s-btn",
      demo: 0,
      render: () => (
        <ul className="spec-row">
          <li>
            <Button look="primary" icon="i-check">
              Enregistrer la séance
            </Button>
          </li>
          <li>
            <Button icon="i-edit">Modifier</Button>
          </li>
          <li>
            <LinkButton look="ghost" href="#s-btn">
              Annuler
            </LinkButton>
          </li>
          <li>
            <Button look="danger" icon="i-trash">
              Supprimer
            </Button>
          </li>
          <li>
            <Button look="danger-solid" icon="i-trash">
              Supprimer
            </Button>
          </li>
          <li>
            <Button small>Se déconnecter</Button>
          </li>
          <li>
            <IconButton icon="i-up" name="Monter la partie 2" title="Monter" />
          </li>
          <li>
            <IconButton icon="i-trash" name="Retirer la partie 2" title="Retirer" look="danger" />
          </li>
          <li>
            <LinkButton href="#s-btn">Un lien en forme de bouton</LinkButton>
          </li>
        </ul>
      ),
    },
    {
      section: "s-btn",
      demo: 1,
      render: () => (
        <>
          <LinkButton look="primary" block icon="i-plus" href="#s-btn">
            Nouvelle séance
          </LinkButton>
          <Button block icon="i-plus">
            Ajouter au catalogue
          </Button>
          <Button look="primary" block icon="i-check">
            Un libellé très long qui passe sur deux lignes sur un petit téléphone sans rien couper
          </Button>
        </>
      ),
    },
    {
      section: "s-btn-dis",
      render: () => (
        <ul className="spec-row">
          <li>
            <Button look="primary" icon="i-check" disabled>
              Enregistrer la séance
            </Button>
          </li>
          <li>
            <Button disabled>Changer</Button>
          </li>
          <li>
            <Button look="danger" icon="i-trash" disabled>
              Supprimer
            </Button>
          </li>
          <li>
            <Button look="danger-solid" icon="i-trash" disabled>
              Supprimer
            </Button>
          </li>
          <li>
            <IconButton icon="i-up" name="Monter la partie 1" title="Monter" disabled />
          </li>
          <li>
            <LinkButton>Afficher les 20 suivantes</LinkButton>
          </li>
        </ul>
      ),
    },
    {
      section: "s-btn-busy",
      without: { "li:nth-child(n+3)": "a busy button cannot be pressed: the enabled ones exist for the page alone" },
      render: () => (
        <ul className="spec-row">
          <li>
            <Button icon="i-plus" busy>
              Ajouter une série
            </Button>
          </li>
          <li>
            <Button look="primary" icon="i-check" busy>
              Enregistrer la séance
            </Button>
          </li>
        </ul>
      ),
    },
    {
      section: "s-btnrow",
      render: () => (
        <ButtonRow>
          <LinkButton icon="i-edit" href="#s-btnrow">
            Modifier
          </LinkButton>
          <LinkButton look="danger" icon="i-trash" href="#s-btnrow">
            Supprimer
          </LinkButton>
        </ButtonRow>
      ),
    },
    {
      section: "s-link",
      render: () => (
        <ul className="spec-row">
          <li>
            <TextLink href="#s-link" icon="i-back">
              Séances
            </TextLink>
          </li>
          <li>
            <TextLink href="#s-link" iconAfter="i-chevron">
              Tous les lifts
            </TextLink>
          </li>
          <li>
            <TextLink href="#s-link" icon="i-edit" name="Modifier le record du 14 nov. 2026, 105 kg">
              Modifier
            </TextLink>
          </li>
        </ul>
      ),
    },
    {
      section: "s-tabs",
      render: () => (
        <LinkTabs
          name="Nombre de reps"
          tabs={[
            { href: "#1", text: "1RM", current: true },
            { href: "#3", text: "3RM" },
            { href: "#5", text: "5RM" },
          ]}
        />
      ),
    },
  ],
} satisfies Examples;
