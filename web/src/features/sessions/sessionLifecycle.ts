import type { Session, SessionActivity, SessionState } from "../../api/sessions";

export type SessionTone = "pending" | "active" | "attention" | "idle" | "failed";

interface SessionStateDescription {
  readonly label: string;
  readonly tone: SessionTone;
  readonly canStart: boolean;
  readonly canStop: boolean;
}

interface SessionStatus {
  readonly label: string;
  readonly tone: SessionTone;
}

const descriptions: Record<SessionState, SessionStateDescription> = {
  Starting: { label: "Starting", tone: "pending", canStart: false, canStop: true },
  Running: { label: "Running", tone: "active", canStart: false, canStop: true },
  Stopped: { label: "Stopped", tone: "idle", canStart: true, canStop: false },
  Failed: { label: "Failed", tone: "failed", canStart: true, canStop: false },
};

const activities: Record<SessionActivity, SessionStatus> = {
  Working: { label: "Working", tone: "pending" },
  WaitingForInput: { label: "Needs you", tone: "attention" },
  Idle: { label: "Done", tone: "active" },
};

export function describeSessionState(state: SessionState): SessionStateDescription {
  return descriptions[state];
}

export function describeSessionStatus(session: Pick<Session, "state" | "activity">): SessionStatus {
  return session.state === "Running" && session.activity ? activities[session.activity] : descriptions[session.state];
}

export function needsAttention(session: Pick<Session, "state" | "activity">): boolean {
  return session.state === "Running" && session.activity === "WaitingForInput";
}

export function hasEnded(session: Pick<Session, "state">): boolean {
  return session.state === "Stopped" || session.state === "Failed";
}

export function countNeedingAttention(sessions: readonly Session[] | undefined): number {
  return sessions?.filter(needsAttention).length ?? 0;
}

export function byMostRecentlyEnded(left: Session, right: Session): number {
  return (right.endedAt ?? right.createdAt).localeCompare(left.endedAt ?? left.createdAt);
}

export function byAttentionThenNewest(left: Session, right: Session): number {
  return Number(needsAttention(right)) - Number(needsAttention(left)) || right.createdAt.localeCompare(left.createdAt);
}
