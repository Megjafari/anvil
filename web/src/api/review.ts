import { postJson, requestJson, requestWithoutContent } from "./http";

export interface ReviewComment {
  readonly id: string;
  // Null for a comment on the whole review.
  readonly path: string | null;
  readonly line: number | null;
  readonly isRemovedLine: boolean;
  readonly code: string | null;
  readonly text: string;
  readonly createdAt: string;
  // Null while it is a draft.
  readonly sentAt: string | null;
}

export interface NewReviewComment {
  readonly text: string;
  readonly path?: string;
  readonly line?: number;
  readonly isRemovedLine?: boolean;
  readonly code?: string;
}

function reviewPath(sessionId: string): string {
  return `/api/sessions/${encodeURIComponent(sessionId)}/review`;
}

export function listReviewComments(sessionId: string, signal?: AbortSignal): Promise<ReviewComment[]> {
  return requestJson<ReviewComment[]>(reviewPath(sessionId), { signal });
}

export function addReviewComment(sessionId: string, comment: NewReviewComment): Promise<ReviewComment> {
  return requestJson<ReviewComment>(`${reviewPath(sessionId)}/comments`, postJson(comment));
}

export function removeReviewComment(sessionId: string, commentId: string): Promise<void> {
  return requestWithoutContent(`${reviewPath(sessionId)}/comments/${encodeURIComponent(commentId)}`, { method: "DELETE" });
}

export function sendReview(sessionId: string, text: string): Promise<ReviewComment[]> {
  return requestJson<ReviewComment[]>(`${reviewPath(sessionId)}/send`, postJson({ text }));
}
