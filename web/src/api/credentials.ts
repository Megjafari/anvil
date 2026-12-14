import { requestJson, requestWithoutContent } from "./http";

export type CredentialKind = "ClaudeCode" | "GitHub";

// Which tokens are set, never their values. isEditable is false when the runner reads them from its environment.
export interface Credentials {
  readonly isEditable: boolean;
  readonly hasClaudeCode: boolean;
  readonly hasGitHub: boolean;
}

export function fetchCredentials(signal?: AbortSignal): Promise<Credentials> {
  return requestJson<Credentials>("/api/credentials", { signal });
}

export function setCredential(kind: CredentialKind, value: string): Promise<void> {
  return requestWithoutContent(`/api/credentials/${kind}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ value }),
  });
}
