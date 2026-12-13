import { ApiError, postJson, requestJson, requestWithoutContent } from "./http";

export type SessionState = "Starting" | "Running" | "Stopped" | "Failed";

export type SessionActivity = "Idle" | "Working" | "WaitingForInput";

export interface Session {
  readonly id: string;
  readonly repositoryId: string;
  // From the first message to Claude, or chosen by you; null until either.
  readonly name: string | null;
  readonly state: SessionState;
  readonly createdAt: string;
  readonly endedAt: string | null;
  readonly failureReason: string | null;
  readonly activity: SessionActivity | null;
  readonly activityChangedAt: string | null;
}

const sessionsPath = "/api/sessions";
const sessionIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function isSessionId(value: string): boolean {
  return sessionIdPattern.test(value);
}

export function shortSessionId(sessionId: string): string {
  return sessionId.replaceAll("-", "").slice(-8);
}

export function sessionPath(sessionId: string): string {
  return `${sessionsPath}/${encodeURIComponent(sessionId)}`;
}

export function listSessions(signal?: AbortSignal): Promise<Session[]> {
  return requestJson<Session[]>(sessionsPath, { signal });
}

export async function fetchSession(sessionId: string, signal?: AbortSignal): Promise<Session | null> {
  try {
    return await requestJson<Session>(sessionPath(sessionId), { signal });
  } catch (error) {
    if (error instanceof ApiError && error.isNotFound) {
      return null;
    }

    throw error;
  }
}

export interface SessionDiff {
  readonly patch: string;
  readonly isTruncated: boolean;
  // A path in neither list was committed in the session.
  readonly stagedPaths: readonly string[];
  readonly unstagedPaths: readonly string[];
  // The session's own commits, newest first.
  readonly commits: readonly SessionCommit[];
}

export interface SessionCommit {
  readonly hash: string;
  readonly subject: string;
}

export function fetchSessionDiff(sessionId: string, signal?: AbortSignal): Promise<SessionDiff> {
  return requestJson<SessionDiff>(`${sessionPath(sessionId)}/diff`, { signal });
}

export interface PushResult {
  readonly branch: string;
  readonly pullRequestUrl: string | null;
}

export interface PullRequest {
  readonly number: number;
  readonly url: string;
  readonly title: string;
  readonly state: "Open" | "Closed" | "Merged";
  // Unknown when the GitHub token may not read checks.
  readonly checks: "None" | "Pending" | "Passing" | "Failing" | "Unknown";
}

// Null when the session's branch has no pull request.
export async function fetchPullRequest(sessionId: string, signal?: AbortSignal): Promise<PullRequest | null> {
  const response = await requestJson<{ pullRequest: PullRequest | null }>(`${sessionPath(sessionId)}/pull-request`, { signal });
  return response.pullRequest;
}

export type FileAction = "Stage" | "Unstage" | "Discard";

export function changeFiles(sessionId: string, action: FileAction, paths: readonly string[]): Promise<void> {
  return requestWithoutContent(`${sessionPath(sessionId)}/files`, postJson({ action, paths }));
}

export function commitSession(sessionId: string, message: string): Promise<void> {
  return requestWithoutContent(`${sessionPath(sessionId)}/commit`, postJson({ message }));
}

export function pushSession(sessionId: string): Promise<PushResult> {
  return requestJson<PushResult>(`${sessionPath(sessionId)}/push`, postJson());
}

export function startSession(repositoryId: string): Promise<Session> {
  return requestJson<Session>(sessionsPath, postJson({ repositoryId }));
}

export function restartSession(sessionId: string): Promise<Session> {
  return requestJson<Session>(`${sessionPath(sessionId)}/start`, postJson());
}

export function stopSession(sessionId: string): Promise<Session> {
  return requestJson<Session>(`${sessionPath(sessionId)}/stop`, postJson());
}

// An empty name goes back to the one from the first message to Claude.
export function renameSession(sessionId: string, name: string): Promise<Session> {
  return requestJson<Session>(sessionPath(sessionId), {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ name }),
  });
}

/** Where a session's work goes: `anvil/<id without dashes>`. */
export function sessionBranch(sessionId: string): string {
  return `anvil/${sessionId.replaceAll("-", "")}`;
}

export function deleteSession(sessionId: string): Promise<void> {
  return requestWithoutContent(sessionPath(sessionId), { method: "DELETE" });
}
