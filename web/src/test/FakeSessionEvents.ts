import type { SessionEventHandlers, SessionEventSource } from "../api/sessionEvents";
import type { Session } from "../api/sessions";

export class FakeSessionEvents implements SessionEventSource {
  private handlers: SessionEventHandlers | null = null;

  constructor(private readonly connectOnSubscribe = true) {}

  get isSubscribed(): boolean {
    return this.handlers !== null;
  }

  subscribe(handlers: SessionEventHandlers): () => void {
    this.handlers = handlers;
    if (this.connectOnSubscribe) {
      handlers.connectionChanged(true);
    }

    return () => {
      this.handlers = null;
    };
  }

  sessionChanged(session: Session): void {
    this.current().sessionChanged(session);
  }

  sessionDeleted(sessionId: string): void {
    this.current().sessionDeleted(sessionId);
  }

  connectionChanged(connected: boolean): void {
    this.current().connectionChanged(connected);
  }

  private current(): SessionEventHandlers {
    if (!this.handlers) {
      throw new Error("Nothing is subscribed to session events.");
    }

    return this.handlers;
  }
}
