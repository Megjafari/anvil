export const sessionsKey = ["sessions"] as const;

export function sessionKey(sessionId: string) {
  return [...sessionsKey, sessionId] as const;
}
