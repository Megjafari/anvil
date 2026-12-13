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

// Sync and health are Argo CD's own words, such as OutOfSync or Degraded; null before Argo CD has said.
export interface ArgoCdApplication {
  readonly namespace: string;
  readonly name: string;
  readonly project: string | null;
  readonly sync: string | null;
  readonly health: string | null;
}

export interface Deployment {
  readonly namespace: string;
  readonly name: string;
  readonly ready: number;
  readonly desired: number;
  readonly images: readonly string[];
}

export interface Cluster {
  readonly hasArgoCd: boolean;
  readonly applications: readonly ArgoCdApplication[];
  readonly deployments: readonly Deployment[];
}

// Null when sessions run with Docker, so there is no cluster to show.
export async function fetchCluster(signal?: AbortSignal): Promise<Cluster | null> {
  return (await requestJson<{ cluster: Cluster | null }>("/api/cluster", { signal })).cluster;
}
