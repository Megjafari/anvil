import { requestJson } from "./http";

export interface CurrentUser {
  readonly login: string | null;
}

export function fetchCurrentUser(signal?: AbortSignal): Promise<CurrentUser> {
  return requestJson<CurrentUser>("/api/me", { signal });
}
