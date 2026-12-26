import { useRef, useState } from "react";
import { catalogues } from "../../catalogues";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { LinkButton } from "../../components/LinkButton";
import { TextField } from "../../components/TextField";
import { allMovements } from "../../data/shared";
import { open } from "../../navigation";
import { type LiftAddition, liftAdditionOf } from "../../rules/lift-add";
import { MOVEMENT_NAME_MAX_LENGTH } from "../../rules/movement-rules";
import { save } from "../../storage/database";
import { newId } from "../../storage/ids";
import { database } from "../../storage/storage";
import { ATHLETE_ID, movements } from "../../storage/tables";
import liftAddFr from "../../texts/liftAdd.fr.json";
import { common, reader } from "../../texts/texts";
import { ProposeLink } from "../report/ProposeLink";

const texts = reader(liftAddFr);

type Refused = Exclude<LiftAddition, { added: unknown }>;

/** « Il manque un lift ? », at the foot of « Lifts » (Lifts/Index.cshtml). `searched` is a filter that found nothing. */
export function AddLift({ searched, onAdded }: { searched: string; onAdded: () => void }) {
  const [typed, setTyped] = useState<string | null>(null);
  const [refused, setRefused] = useState<Refused | "failed" | null>(null);
  const [saving, setSaving] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  const name = typed ?? searched;

  async function add() {
    setSaving(true);
    try {
      const data = await database();
      const addition = liftAdditionOf(
        name,
        (await allMovements(data)).values(),
        catalogues.movements,
        catalogues.aliases,
        ATHLETE_ID,
        new Date().toISOString(),
        newId,
      );
      if (!("added" in addition)) {
        setRefused(addition);
        form.current?.querySelector("input")?.focus();
        return;
      }
      await data.write(save(movements, addition.added));
      setTyped(null);
      setRefused(null);
      onAdded();
      open(`/lifts/${addition.added.id}/added`);
    } catch {
      setRefused("failed");
    } finally {
      setSaving(false);
    }
  }

  const error =
    refused === null
      ? undefined
      : refused === "failed"
        ? common("Page.Failed")
        : refused.error === "length"
          ? texts("Add.Error.Length")
          : texts("Add.Error.Duplicate", refused.existing.name);
  const existing = refused !== null && refused !== "failed" && refused.error === "duplicate" ? refused.existing : null;
  return (
    <Card labelledBy="add-lift-h" gap="md">
      <h2 id="add-lift-h">{texts("Add.Title")}</h2>
      <form
        ref={form}
        className="stack"
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          if (!saving) void add();
        }}
      >
        <TextField
          label={texts("Add.Name")}
          hint={texts("Add.Hint")}
          error={error}
          maxLength={MOVEMENT_NAME_MAX_LENGTH}
          value={name}
          onChange={(value) => {
            setTyped(value);
            setRefused(null);
          }}
        />
        {existing?.isLift && (
          <LinkButton block href={`#/lifts/${existing.id}`}>
            {texts("Add.Open", existing.name)}
          </LinkButton>
        )}
        <Button type="submit" block icon="i-plus" busy={saving}>
          {texts("Add.Submit")}
        </Button>
        {name.trim() && !existing && <ProposeLink movement={name.trim()} />}
      </form>
    </Card>
  );
}
