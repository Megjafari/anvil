const sessionParameter = "session";
const sessionIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function sessionIdFromUrl(): string | null {
  const requested = new URLSearchParams(window.location.search).get(sessionParameter);
  return requested && sessionIdPattern.test(requested) ? requested.toLowerCase() : null;
}
