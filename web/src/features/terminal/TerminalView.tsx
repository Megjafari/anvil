import { useRef } from "react";
import type { ConnectionState } from "./TerminalConnection";
import { useTerminalSession } from "./useTerminalSession";

const stateLabels: Record<ConnectionState, string> = {
  loading: "Loading session",
  connecting: "Connecting",
  connected: "Connected",
  reconnecting: "Reconnecting",
  missing: "Session not found",
  notRunning: "Session is not running",
  failed: "Could not load session",
};

interface TerminalViewProps {
  readonly sessionId: string;
}

export function TerminalView({ sessionId }: TerminalViewProps) {
  const container = useRef<HTMLDivElement>(null);
  const state = useTerminalSession(sessionId, container);

  return (
    <main className="terminal-page">
      <header className="status-bar">
        <span className="session-id">{sessionId.slice(0, 8)}</span>
        <span className="connection-state" data-state={state} role="status">
          {stateLabels[state]}
        </span>
      </header>
      <div ref={container} className="terminal" />
    </main>
  );
}
