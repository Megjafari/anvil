import { requestJson } from "./http";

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
