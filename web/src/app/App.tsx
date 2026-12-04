import { useState } from "react";
import { TerminalView } from "../features/terminal/TerminalView";
import { sessionIdFromUrl } from "./sessionIdFromUrl";

export function App() {
  const [sessionId] = useState(sessionIdFromUrl);
  return <TerminalView sessionId={sessionId} />;
}
