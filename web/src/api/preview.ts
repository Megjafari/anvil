import { requestJson, requestWithoutContent } from "./http";

export interface Preview {
  // Where the preview opens; null until ANVIL_PREVIEW_URL is set.
  readonly url: string | null;
  readonly sessionId: string | null;
  readonly port: number | null;
}

export function fetchPreview(signal?: AbortSignal): Promise<Preview> {
  return requestJson<Preview>("/api/preview", { signal });
}

export function showPreview(sessionId: string, port: number): Promise<Preview> {
  return requestJson<Preview>(`/api/sessions/${encodeURIComponent(sessionId)}/preview`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ port }),
  });
}

export function closePreview(): Promise<void> {
  return requestWithoutContent("/api/preview", { method: "DELETE" });
}
