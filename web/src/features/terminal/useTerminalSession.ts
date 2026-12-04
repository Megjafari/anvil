import { useEffect, useState, type RefObject } from "react";
import { fetchSession } from "../../api/sessions";
import { createTerminal } from "./createTerminal";
import { TerminalConnection, type ConnectionState } from "./TerminalConnection";

export function useTerminalSession(sessionId: string, container: RefObject<HTMLElement | null>): ConnectionState {
  const [state, setState] = useState<ConnectionState>("loading");

  useEffect(() => {
    const element = container.current;
    if (!element) {
      return;
    }

    const { terminal, dispose: disposeTerminal } = createTerminal(element);
    const connection = new TerminalConnection(sessionId, terminal, setState);
    const input = terminal.onData((data) => {
      connection.sendInput(data);
    });
    const resize = terminal.onResize(() => {
      connection.sendSize();
    });
    const abort = new AbortController();

    fetchSession(sessionId, abort.signal).then(
      (session) => {
        if (!session) {
          setState("missing");
        } else if (session.state !== "Running") {
          setState("notRunning");
        } else {
          connection.open();
        }
      },
      () => {
        if (!abort.signal.aborted) {
          setState("failed");
        }
      },
    );

    return () => {
      abort.abort();
      input.dispose();
      resize.dispose();
      connection.close();
      disposeTerminal();
    };
  }, [sessionId, container]);

  return state;
}
