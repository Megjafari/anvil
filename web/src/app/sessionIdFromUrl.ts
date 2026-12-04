const sessionParameter = "session";
const sessionIdPattern = /^[0-9a-f]{32}$/;

export function sessionIdFromUrl(): string {
  const url = new URL(window.location.href);
  const requested = url.searchParams.get(sessionParameter)?.replaceAll("-", "").toLowerCase();
  if (requested && sessionIdPattern.test(requested)) {
    return requested;
  }

  const created = crypto.randomUUID().replaceAll("-", "");
  url.searchParams.set(sessionParameter, created);
  window.history.replaceState(null, "", url);
  return created;
}
