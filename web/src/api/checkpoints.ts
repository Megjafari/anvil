import { postJson, requestJson, requestWithoutContent } from "./http";

export interface Checkpoint {
  readonly id: string;
  readonly label: string;
  readonly createdAt: string;
}

// Status is git's letter for what restoring does to the file: A brings it back, D removes it, M or T changes it back.
export interface CheckpointFile {
  readonly status: string;
  readonly path: string;
}

export interface CheckpointChanges {
  readonly commitsSince: number;
  readonly files: readonly CheckpointFile[];
}

function checkpointsPath(sessionId: string): string {
  return `/api/sessions/${encodeURIComponent(sessionId)}/checkpoints`;
}

export function listCheckpoints(sessionId: string, signal?: AbortSignal): Promise<Checkpoint[]> {
  return requestJson<Checkpoint[]>(checkpointsPath(sessionId), { signal });
}

export function saveCheckpoint(sessionId: string): Promise<{ readonly id: string }> {
  return requestJson<{ id: string }>(checkpointsPath(sessionId), postJson());
}

export function fetchCheckpointChanges(sessionId: string, checkpointId: string, signal?: AbortSignal): Promise<CheckpointChanges> {
  return requestJson<CheckpointChanges>(`${checkpointsPath(sessionId)}/${encodeURIComponent(checkpointId)}/changes`, { signal });
}

export function restoreCheckpoint(sessionId: string, checkpointId: string): Promise<void> {
  return requestWithoutContent(`${checkpointsPath(sessionId)}/${encodeURIComponent(checkpointId)}/restore`, postJson());
}
