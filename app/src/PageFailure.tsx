import { Component, type ReactNode } from "react";
import { Alert } from "./components/Alert";
import { BackTitle } from "./components/BackTitle";
import { Button } from "./components/Button";
import { BACK } from "./navigation";
import { isTab } from "./tabs";
import { common } from "./texts/texts";

/** Around a page: an error in it, or in its reader, takes its place alone, and the rest of the app goes on. */
export class PageFailure extends Component<{ address: string; children: ReactNode }, { failed: boolean }> {
  override state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  override render() {
    const { address, children } = this.props;
    if (!this.state.failed) return children;
    return (
      <div className="stack">
        {isTab(address) ? <h1>{common("App.Name")}</h1> : <BackTitle href={BACK} title={common("App.Name")} />}
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
        <Button onClick={() => this.setState({ failed: false })}>{common("Page.Failed.Retry")}</Button>
      </div>
    );
  }
}
