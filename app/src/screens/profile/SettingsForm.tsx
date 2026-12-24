import type { ReactNode } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { BACK } from "../../navigation";
import { SaveFailed } from "../skills/SaveFailed";
import { texts } from "./texts";

/**
 * The title of a page of the settings, with the way back to Profil: _SettingsTitle.cshtml. `form`: the way out of a form
 * or a question, which says « Retour » alone: _Back.cshtml.
 */
export function SettingsTitle({ title, form }: { title: string; form?: boolean | undefined }) {
  return <BackTitle href={BACK} {...(!form && { backName: texts("Back") })} title={title} />;
}

/** « Enregistrer », at the bottom of a form. */
export function SaveBar({ busy }: { busy: boolean }) {
  return (
    <ActionBar>
      <Button type="submit" look="primary" icon="i-check" busy={busy}>
        {texts("Save")}
      </Button>
    </ActionBar>
  );
}

/** A page of the settings: its title, its fields and « Enregistrer ». */
export function SettingsForm({
  title,
  form,
  busy,
  failed,
  onSave,
  children,
}: {
  title: string;
  form?: boolean;
  busy: boolean;
  failed: boolean;
  onSave: () => void;
  children: ReactNode;
}) {
  return (
    <form
      className="stack-lg"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        onSave();
      }}
    >
      <SettingsTitle title={title} form={form} />
      {failed && <SaveFailed />}
      {children}
      <SaveBar busy={busy} />
    </form>
  );
}
