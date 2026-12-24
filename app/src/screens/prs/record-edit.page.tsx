import { useToday } from "../../clock";
import { EmptyState } from "../../components/EmptyState";
import { LinkButton } from "../../components/LinkButton";
import { correctRecord } from "../../data/records";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { frenchNumber } from "../../rules/french";
import { database } from "../../storage/storage";
import { common } from "../../texts/texts";
import { RecordForm } from "./RecordForm";
import { liftAddress, openLift } from "./recordPages";
import { readRecord } from "./recordReaders";
import { recordTexts as texts } from "./recordTexts";

// « Modifier le record » (Prs/Edit.cshtml). The lift does not change.

function Edit({ id }: { id: string }) {
  const today = useToday();
  const found = useData(readRecord, id);
  if (found === undefined) return null;
  if (found === null) return <EmptyState picture="i-info" level={1} title={common("Screen.None")} />;
  const { record, lift } = found;
  return (
    <RecordForm
      key={record.id}
      title={texts("Edit.Title")}
      today={today}
      initial={{
        reps: record.reps,
        load: frenchNumber(record.loadKg, "0.##"),
        date: record.performedOn,
        note: record.note ?? "",
      }}
      lift={() => (
        <p>
          <span className="muted">{texts("Edit.Lift")}</span> <strong>{lift}</strong>
        </p>
      )}
      submit={texts("Edit.Submit")}
      onSubmit={async (values) => {
        const written = await correctRecord(await database(), id, values, today);
        if (written?.errors) return written.errors;
        if (written) openLift(written.movementId, liftAddress(written.movementId, values.reps ?? 1));
        return null;
      }}
    >
      <LinkButton look="danger" block icon="i-trash" href={`#/prs/${id}/delete`}>
        {texts("Edit.Delete")}
      </LinkButton>
    </RecordForm>
  );
}

export default page("/prs/:id/edit", Edit);
