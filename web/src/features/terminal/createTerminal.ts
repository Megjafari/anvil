import { FitAddon } from "@xterm/addon-fit";
import { Terminal } from "@xterm/xterm";

export interface MountedTerminal {
  readonly terminal: Terminal;
  readonly dispose: () => void;
}

export function createTerminal(element: HTMLElement): MountedTerminal {
  const terminal = new Terminal({
    cursorBlink: true,
    fontFamily: 'ui-monospace, "SF Mono", Menlo, Consolas, monospace',
    fontSize: 14,
    scrollback: 5000,
    theme: { background: "#0a0a0a", foreground: "#ece7e0", cursor: "#c8783f", selectionBackground: "#3a342e" },
  });
  const fit = new FitAddon();
  terminal.loadAddon(fit);
  terminal.open(element);
  fit.fit();

  const resizeObserver = new ResizeObserver(() => {
    fit.fit();
  });
  resizeObserver.observe(element);

  return {
    terminal,
    dispose: () => {
      resizeObserver.disconnect();
      terminal.dispose();
    },
  };
}

