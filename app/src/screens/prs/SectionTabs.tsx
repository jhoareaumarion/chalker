import { SectionLinks } from "../../components/SectionLinks";
import { texts } from "./words";

export type Section = "/prs" | "/prs/progress" | "/lifts";

/** The pages of « Haltéro ». « Progrès » goes only when the athlete hid their weight. */
export function SectionTabs({ current, showsProgress }: { current: Section; showsProgress: boolean }) {
  const link = (address: Section, text: string) => ({ href: `#${address}`, text, current: address === current });
  return (
    <SectionLinks
      name={texts("Tabs.Label")}
      links={[
        link("/prs", texts("Tabs.Pr")),
        ...(showsProgress ? [link("/prs/progress", texts("Tabs.Progress"))] : []),
        link("/lifts", texts("Tabs.Lifts")),
      ]}
    />
  );
}
