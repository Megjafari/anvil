import { useEffect, useState, type RefObject } from "react";
import { createTerminal } from "./createTerminal";
import { TerminalConnection, type ConnectionState } from "./TerminalConnection";

export function useTerminalSession(sessionId: string, container: RefObject<HTMLElement | null>): ConnectionState {
  const [state, setState] = useState<ConnectionState>("connecting");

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
    connection.open();

    return () => {
      input.dispose();
      resize.dispose();
      connection.close();
      disposeTerminal();
    };
  }, [sessionId, container]);

  return state;
}
