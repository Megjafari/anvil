import { HubConnectionBuilder, LogLevel, type HubConnection } from "@microsoft/signalr";
import type { Session } from "./sessions";

export interface SessionEventHandlers {
  readonly sessionChanged: (session: Session) => void;
  readonly sessionDeleted: (sessionId: string) => void;
  readonly connectionChanged: (connected: boolean) => void;
}

export interface SessionEventSource {
  subscribe(handlers: SessionEventHandlers): () => void;
}

const hubPath = "/api/hubs/sessions";
const maxRetryDelayMs = 30_000;

export function retryDelayMs(attempt: number): number {
  return Math.min(maxRetryDelayMs, 1_000 * 2 ** attempt);
}

export function createSignalRSessionEvents(): SessionEventSource {
  return { subscribe: (handlers) => new SessionHubSubscription(handlers).unsubscribe };
}

class SessionHubSubscription {
  private readonly connection: HubConnection;
  private attempt = 0;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;
  private stopped = false;

  constructor(private readonly handlers: SessionEventHandlers) {
    this.connection = new HubConnectionBuilder()
      .withUrl(hubPath)
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: ({ previousRetryCount }) => retryDelayMs(previousRetryCount) })
      .configureLogging(LogLevel.Warning)
      .build();
    this.connection.on("SessionChanged", handlers.sessionChanged);
    this.connection.on("SessionDeleted", handlers.sessionDeleted);
    this.connection.onreconnecting(() => { handlers.connectionChanged(false); });
    this.connection.onreconnected(() => { handlers.connectionChanged(true); });
    this.connection.onclose(() => { this.disconnected(); });
    void this.connect();
  }

  readonly unsubscribe = () => {
    this.stopped = true;
    clearTimeout(this.retryTimer);
    void this.connection.stop();
  };

  private async connect(): Promise<void> {
    try {
      await this.connection.start();
    } catch {
      this.disconnected();
      return;
    }

    if (this.stopped) {
      return;
    }

    this.attempt = 0;
    this.handlers.connectionChanged(true);
  }

  private disconnected(): void {
    if (this.stopped) {
      return;
    }

    this.handlers.connectionChanged(false);
    this.retryTimer = setTimeout(() => void this.connect(), retryDelayMs(this.attempt++));
  }
}
