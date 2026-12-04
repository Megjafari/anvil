const runnerBasePath = "/runner";

export function sessionPath(sessionId: string): string {
  return `${runnerBasePath}/sessions/${encodeURIComponent(sessionId)}`;
}

export async function startSession(sessionId: string, signal: AbortSignal): Promise<void> {
  const response = await fetch(sessionPath(sessionId), { method: "PUT", signal });
  if (!response.ok) {
    throw new Error(`Starting session ${sessionId} failed with status ${String(response.status)}.`);
  }
}
