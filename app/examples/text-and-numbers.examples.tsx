import { Card } from "../src/components/Card";
import { Count } from "../src/components/Count";
import { Gain } from "../src/components/Gain";
import { Icon } from "../src/components/Icon";
import { Score } from "../src/components/Score";
import type { Examples } from "./example";

export default {
  specimen: "text-and-numbers",
  leftOut: { "s-util": "classes of the text, used as they are: .muted, .small, .num, .center, .nowrap, .prewrap" },
  examples: [
    {
      section: "s-head",
      without: { ":scope > :nth-child(5)": "the site gives every session a title: .untitled is not used" },
      render: () => (
        <>
          <div className="stack-sm">
            <p className="eyebrow">Jeudi 3 décembre 2026</p>
            <h1>WOD du jeudi</h1>
          </div>
          <h2>Dernières séances</h2>
          <h3>Prérequis</h3>
          <Card gap="sm">
            <p className="eyebrow">jeu. 3 déc. 2026</p>
            <h3 className="item-title">WOD du jeudi</h3>
          </Card>
          <Card>
            <h2 className="item-title item-title-split">
              Back squat <Icon name="i-chevron" />
            </h2>
          </Card>
          <Card>
            <h2 className="item-title item-title-split">
              Single-arm dumbbell overhead walking lunge with a deliberately long name <Icon name="i-chevron" />
            </h2>
          </Card>
        </>
      ),
    },
    {
      section: "s-num",
      without: {
        ":scope > :nth-child(5)": "the result of a calculation in a form: with the forms, Computed",
        ":scope > :nth-child(7)": "the site does not use .count-xl",
        ".big-code": "the pages of errors of the server, which the app does not have",
      },
      render: () => (
        <>
          <Score>5+12</Score>
          <Score>8:42</Score>
          <Score unit="intervalles @ 60 kg">6/10</Score>
          <Score unit="kg">97,5</Score>
          <p>
            <Count>3/6</Count>
          </p>
          <p>
            <Gain>+2,5 kg</Gain> <Gain>premier record</Gain>
          </p>
        </>
      ),
    },
  ],
} satisfies Examples;
