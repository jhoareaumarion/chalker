import { useState } from "react";
import { account } from "../../account/account";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { SectionHead } from "../../components/SectionHead";
import type { Report } from "../../reports/queue";
import { reports } from "../../reports/reports";
import { useStore } from "../../store";
import { texts } from "./words";

/** Those that wait for a network, each with the way to delete it. */
export function Waiting() {
  const waiting = useStore(reports.waiting);
  const signedIn = useStore(account);
  const [deleting, setDeleting] = useState<Report | null>(null);
  if (waiting.length === 0) return null;
  return (
    <section className="stack-sm" aria-labelledby="report-waiting">
      <SectionHead id="report-waiting" title={texts("Waiting.Title")} />
      {waiting.map((report) => (
        <Card key={report.id} gap="sm">
          <p className="item-title">{report.title}</p>
          <p className="muted small">
            {signedIn.state === "signed-in" && signedIn.name === report.account
              ? texts("Waiting.Note")
              : texts("Waiting.SignIn", report.account)}
          </p>
          <Button
            look="ghost"
            block
            name={texts("Waiting.Delete.Name", report.title)}
            onClick={() => setDeleting(report)}
          >
            {texts("Waiting.Delete")}
          </Button>
        </Card>
      ))}
      <ConfirmDialog
        open={deleting !== null}
        onClose={() => setDeleting(null)}
        title={texts("Waiting.Delete.Question")}
        confirm={{
          text: texts("Waiting.Delete"),
          look: "danger-solid",
          icon: "i-trash",
          onClick: () => {
            if (deleting) reports.remove(deleting.id);
            setDeleting(null);
          },
        }}
      >
        <p>{texts("Waiting.Delete.Note")}</p>
      </ConfirmDialog>
    </section>
  );
}
