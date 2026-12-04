import type { SessionState } from "../../api/sessions";

export type SessionTone = "pending" | "active" | "idle" | "failed";

interface SessionStateDescription {
  readonly label: string;
  readonly tone: SessionTone;
  readonly canStart: boolean;
  readonly canStop: boolean;
}

const descriptions: Record<SessionState, SessionStateDescription> = {
  Starting: { label: "Starting", tone: "pending", canStart: false, canStop: true },
  Running: { label: "Running", tone: "active", canStart: false, canStop: true },
  Stopped: { label: "Stopped", tone: "idle", canStart: true, canStop: false },
  Failed: { label: "Failed", tone: "failed", canStart: true, canStop: false },
};

export function describeSessionState(state: SessionState): SessionStateDescription {
  return descriptions[state];
}
