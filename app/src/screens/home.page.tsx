import { page } from "../page";
import { common } from "../texts/texts";
import { UpdateNotice } from "../update/UpdateNotice";
import { NoScreen } from "./NoScreen";

function Home() {
  return (
    <div className="stack">
      <h1>{common("Nav.Home")}</h1>
      <UpdateNotice />
      <NoScreen icon="i-home" />
    </div>
  );
}

export default page("/", Home);
