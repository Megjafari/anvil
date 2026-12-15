import { requestJson, requestWithoutContent } from "./http";

// CPU is the share of one core, so two busy cores make 200.
export interface SessionUsage {
  readonly id: string;
  readonly cpuPercent: number;
  readonly memoryBytes: number;
}

export interface ServerUsage {
  readonly cpuCount: number;
  readonly loadAverage: number;
  readonly memoryTotalBytes: number;
  readonly memoryAvailableBytes: number;
  readonly diskTotalBytes: number;
  readonly diskFreeBytes: number;
  readonly sessions: readonly SessionUsage[];
}

export function fetchServerUsage(signal?: AbortSignal): Promise<ServerUsage> {
  return requestJson<ServerUsage>("/api/server", { signal });
}

// A container or pod the runner keeps for a session; isKnown is false when Anvil has no such session.
export interface SessionContainer {
  readonly sessionId: string;
  readonly state: string;
  readonly createdAt: string | null;
  readonly isKnown: boolean;
}

export function listContainers(signal?: AbortSignal): Promise<SessionContainer[]> {
  return requestJson<SessionContainer[]>("/api/server/containers", { signal });
}

// Removes the container and its volumes, so the work in it is gone. Only for one Anvil does not know.
export function removeContainer(sessionId: string): Promise<void> {
  return requestWithoutContent(`/api/server/containers/${encodeURIComponent(sessionId)}`, { method: "DELETE" });
}

// isBehind: a running session runs an older build than the tag points to now, so the server should pull it.
// runningDigests is empty when no running session uses the image.
export interface AgentImage {
  readonly image: string;
  readonly latestDigest: string | null;
  readonly runningDigests: readonly string[];
  readonly isBehind: boolean;
}

export function fetchAgentImages(signal?: AbortSignal): Promise<AgentImage[]> {
  return requestJson<AgentImage[]>("/api/server/agent-images", { signal });
}
