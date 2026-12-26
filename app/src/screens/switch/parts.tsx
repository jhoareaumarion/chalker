import type { ReactNode } from "react";
import { useSignIn } from "../../account/useSignIn";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon, type IconName } from "../../components/Icon";
import { BACK } from "../../navigation";
import { texts } from "../../switch/words";

/** « Copier à nouveau », « Commencer », « Réessayer »: « Plus tard » is always beside it, but where nothing can wait. */
export const Actions = ({ onLater, children }: { onLater: () => void; children: ReactNode }) => (
  <ActionBar>
    <Button look="ghost" onClick={onLater}>
      {texts("Later")}
    </Button>
    {children}
  </ActionBar>
);

/** A screen of the switch, with the way back at the left of its title. */
export const Titled = ({ title, note, children }: { title: string; note?: string; children: ReactNode }) => (
  <div className="stack">
    <div className="stack-sm">
      <BackTitle href={BACK} title={title} />
      {note && <p>{note}</p>}
    </div>
    {children}
  </div>
);

export const Fact = ({ icon, name, children }: { icon: IconName; name: string; children: ReactNode }) => (
  <li>
    <Icon name={icon} />
    <span>
      <strong>{name}</strong> {children}
    </span>
  </li>
);

/** The sign-in has ended in the middle: what is done stays, and the same step goes on. */
export function SignedOut({
  title,
  onLater,
  onSignedIn,
}: {
  title: string;
  onLater: () => void;
  onSignedIn: () => void;
}) {
  const { busy, start } = useSignIn(onSignedIn);
  return (
    <Titled title={title}>
      <Alert kind="warn" role="status" title={texts("SignedOut")}>
        <p>{texts("SignedOut.Note")}</p>
      </Alert>
      <Actions onLater={onLater}>
        <Button look="primary" busy={busy} onClick={() => void start()}>
          {texts("SignIn")}
        </Button>
      </Actions>
    </Titled>
  );
}
