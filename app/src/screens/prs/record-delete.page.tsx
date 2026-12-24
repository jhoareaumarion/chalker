import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { DefinitionList } from "../../components/DefinitionList";
import { EmptyState } from "../../components/EmptyState";
import { LinkButton } from "../../components/LinkButton";
import { deleteRecord } from "../../data/records";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { frenchDay, frenchNumber } from "../../rules/french";
import { database } from "../../storage/storage";
import { common, componentTexts } from "../../texts/texts";
import { liftAddress, openLift } from "./recordPages";
import { readRecord } from "./recordReaders";
import { recordTexts as texts } from "./recordTexts";
import { useAction } from "./useAction";

// « Supprimer ce record ? » (Prs/Delete.cshtml): it asks first.

function Delete({ id }: { id: string }) {
  const found = useData(readRecord, id);
  const { busy, run } = useAction();
  if (found === undefined) return null;
  if (found === null) return <EmptyState picture="i-info" level={1} title={common("Screen.None")} />;
  const { record, lift } = found;
  const remove = () =>
    run(async () => {
      await deleteRecord(await database(), id);
      openLift(record.movementId, liftAddress(record.movementId, record.reps));
    });
  return (
    <div className="stack-lg">
      <BackTitle href={BACK} title={texts("Delete.Title")} />
      <Card>
        <DefinitionList
          items={[
            { term: texts("Record.Lift"), value: lift },
            {
              term: texts("Delete.Max"),
              value: `${record.reps}RM · ${texts("Load", frenchNumber(record.loadKg, "0.##"))}`,
              num: true,
            },
            { term: texts("Record.Date"), value: frenchDay(record.performedOn, "d MMMM yyyy") },
            ...(record.note === null ? [] : [{ term: texts("Record.Note"), value: record.note }]),
          ]}
        />
      </Card>
      <Alert kind="warn">{texts("Delete.Warning")}</Alert>
      <ActionBar>
        <LinkButton look="ghost" href={BACK}>
          {componentTexts("Cancel")}
        </LinkButton>
        <Button look="danger-solid" icon="i-trash" busy={busy} onClick={remove}>
          {texts("Delete.Submit")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/prs/:id/delete", Delete);
