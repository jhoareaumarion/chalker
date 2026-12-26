import { useState } from "react";
import { account } from "../../account/account";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { IconButton } from "../../components/IconButton";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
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
      <List>
        {waiting.map((report) => (
          <Row
            key={report.id}
            title={report.title}
            note={
              signedIn.state === "signed-in" && signedIn.name === report.account
                ? texts("Waiting.Note")
                : texts("Waiting.SignIn", report.account)
            }
            action={
              <IconButton
                icon="i-trash"
                name={texts("Waiting.Delete.Name", report.title)}
                look="ghost"
                onClick={() => setDeleting(report)}
              />
            }
          />
        ))}
      </List>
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
