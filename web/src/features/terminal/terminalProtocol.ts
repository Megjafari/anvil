import { sessionPath } from "../../api/sessions";

export interface TerminalSize {
  readonly columns: number;
  readonly rows: number;
}

export function resizeMessage(size: TerminalSize): string {
  return JSON.stringify({ type: "resize", columns: size.columns, rows: size.rows });
}

export function terminalUrl(sessionId: string, size: TerminalSize): string {
  const url = new URL(`${sessionPath(sessionId)}/terminal`, window.location.href);
  url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
  url.searchParams.set("columns", String(size.columns));
  url.searchParams.set("rows", String(size.rows));
  return url.toString();
}
