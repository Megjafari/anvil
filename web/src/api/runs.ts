import { postJson, requestJson, requestWithoutContent } from "./http";

export type RunKind = "Build" | "Test";

export interface Run {
  readonly id: string;
  readonly name: string;
  readonly command: string;
  readonly state: "Running" | "Finished" | "Interrupted";
  readonly exitCode: number | null;
  readonly startedAt: string;
  readonly finishedAt: string | null;
}

export interface RunOutput {
  readonly run: Run;
  readonly output: string;
  readonly isTruncated: boolean;
}

function runsPath(sessionId: string): string {
  return `/api/sessions/${encodeURIComponent(sessionId)}/runs`;
}

export function listRuns(sessionId: string, signal?: AbortSignal): Promise<Run[]> {
  return requestJson<Run[]>(runsPath(sessionId), { signal });
}

export function fetchRun(sessionId: string, runId: string, signal?: AbortSignal): Promise<RunOutput> {
  return requestJson<RunOutput>(`${runsPath(sessionId)}/${runId}`, { signal });
}

export function startRun(sessionId: string, kind: RunKind): Promise<{ readonly id: string }> {
  return requestJson<{ id: string }>(runsPath(sessionId), postJson({ kind }));
}

export function stopRun(sessionId: string, runId: string): Promise<void> {
  return requestWithoutContent(`${runsPath(sessionId)}/${runId}/stop`, postJson());
}
