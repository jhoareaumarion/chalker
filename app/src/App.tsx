import { Icon } from "./components/Icon";
import { common } from "./texts/texts";

export function App() {
  return (
    <main className="page">
      <div className="empty empty-screen">
        <Icon name="i-dumbbell" />
        <h1>{common("App.Name")}</h1>
      </div>
    </main>
  );
}
