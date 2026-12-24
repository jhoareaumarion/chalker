import { page } from "../../page";
import { NewRecord } from "./NewRecord";

export default page("/prs/new", () => <NewRecord lift={null} />);
