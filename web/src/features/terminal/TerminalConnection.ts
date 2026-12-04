import type { Terminal } from "@xterm/xterm";
import { resizeMessage, terminalUrl, type TerminalSize } from "./terminalProtocol";

export type ConnectionState = "loading" | "connecting" | "connected" | "reconnecting" | "missing" | "notRunning" | "failed";

const initialRetryDelayMs = 500;
const maximumRetryDelayMs = 10_000;
const encoder = new TextEncoder();

export class TerminalConnection {
  private readonly sessionId: string;
  private readonly terminal: Terminal;
  private readonly reportState: (state: ConnectionState) => void;
  private socket: WebSocket | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;
  private failedAttempts = 0;
  private closed = false;

  constructor(sessionId: string, terminal: Terminal, reportState: (state: ConnectionState) => void) {
    this.sessionId = sessionId;
    this.terminal = terminal;
    this.reportState = reportState;
  }

  open(): void {
    if (this.closed) {
      return;
    }

    this.reportState(this.failedAttempts === 0 ? "connecting" : "reconnecting");
    const socket = new WebSocket(terminalUrl(this.sessionId, this.size()));
    socket.binaryType = "arraybuffer";
    socket.onopen = () => {
      this.failedAttempts = 0;
      this.terminal.reset();
      this.reportState("connected");
    };
    socket.onmessage = (event: MessageEvent<ArrayBuffer>) => {
      this.terminal.write(new Uint8Array(event.data));
    };
    socket.onclose = () => {
      this.scheduleReconnect();
    };
    this.socket = socket;
  }

  sendInput(data: string): void {
    this.sendWhenOpen(encoder.encode(data));
  }

  sendSize(): void {
    this.sendWhenOpen(resizeMessage(this.size()));
  }

  close(): void {
    this.closed = true;
    clearTimeout(this.retryTimer);
    this.socket?.close();
  }

  private sendWhenOpen(message: string | Uint8Array<ArrayBuffer>): void {
    if (this.socket?.readyState === WebSocket.OPEN) {
      this.socket.send(message);
    }
  }

  private scheduleReconnect(): void {
    if (this.closed) {
      return;
    }

    this.failedAttempts += 1;
    this.reportState("reconnecting");
    const delay = Math.min(initialRetryDelayMs * 2 ** (this.failedAttempts - 1), maximumRetryDelayMs);
    this.retryTimer = setTimeout(() => {
      this.open();
    }, delay);
  }

  private size(): TerminalSize {
    return { columns: this.terminal.cols, rows: this.terminal.rows };
  }
}
