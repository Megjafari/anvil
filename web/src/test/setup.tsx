import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";

vi.mock("../features/terminal/TerminalView", () => ({
  TerminalView: ({ sessionId }: { readonly sessionId: string }) => <div>Terminal for {sessionId}</div>,
}));

afterEach(() => {
  cleanup();
});
