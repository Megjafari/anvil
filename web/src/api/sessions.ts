export type SessionState = "Starting" | "Running" | "Stopped" | "Failed";

export interface Session {
  readonly id: string;
  readonly repositoryId: string;
  readonly state: SessionState;
  readonly createdAt: string;
  readonly endedAt: string | null;
  readonly failureReason: string | null;
}

export function sessionPath(sessionId: string): string {
  return `/api/sessions/${encodeURIComponent(sessionId)}`;
}

export async function fetchSession(sessionId: string, signal: AbortSignal): Promise<Session | null> {
  const response = await fetch(sessionPath(sessionId), { signal });
  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`Loading session ${sessionId} failed with status ${String(response.status)}.`);
  }

  return (await response.json()) as Session;
}
