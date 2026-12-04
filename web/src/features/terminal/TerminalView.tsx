import { useRef } from "react";
import type { ConnectionState } from "./TerminalConnection";
import { useTerminalSession } from "./useTerminalSession";

const stateLabels: Record<Exclude<ConnectionState, "connected">, string> = {
  connecting: "Connecting…",
  reconnecting: "Connection lost, reconnecting…",
};

interface TerminalViewProps {
  readonly sessionId: string;
}

export function TerminalView({ sessionId }: TerminalViewProps) {
  const container = useRef<HTMLDivElement>(null);
  const state = useTerminalSession(sessionId, container);

  return (
    <div className="relative flex min-h-0 flex-1 flex-col">
      <div ref={container} className="min-h-0 flex-1 p-2" />
      {state !== "connected" && (
        <p
          role="status"
          className="absolute inset-x-0 bottom-0 border-t border-line bg-surface/95 px-4 py-2 text-center text-xs text-muted"
        >
          {stateLabels[state]}
        </p>
      )}
    </div>
  );
}
