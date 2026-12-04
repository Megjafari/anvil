import { useState } from "react";
import { TerminalView } from "../features/terminal/TerminalView";
import { sessionIdFromUrl } from "./sessionIdFromUrl";

export function App() {
  const [sessionId] = useState(sessionIdFromUrl);

  if (!sessionId) {
    return (
      <main className="empty-state">
        <p>No session selected.</p>
        <p className="hint">Open a session with ?session=&lt;id&gt;.</p>
      </main>
    );
  }

  return <TerminalView sessionId={sessionId} />;
}
