import type { Run } from "../../api/runs";

export function formatDuration(milliseconds: number): string {
  const seconds = Math.max(0, milliseconds) / 1000;
  if (seconds < 10) {
    return `${seconds.toFixed(1)} s`;
  }

  const whole = Math.round(seconds);
  return whole < 60 ? `${String(whole)} s` : `${String(Math.floor(whole / 60))} min ${String(whole % 60)} s`;
}

export function describeRun(run: Run): { readonly label: string; readonly tone: "muted" | "success" | "danger" | "ink" } {
  switch (run.state) {
    case "Running":
      return { label: "Running", tone: "ink" };
    case "Interrupted":
      return { label: "Stopped", tone: "muted" };
    default:
      return run.exitCode === 0
        ? { label: "Passed", tone: "success" }
        : { label: `Failed (exit ${String(run.exitCode ?? "?")})`, tone: "danger" };
  }
}

// Colours and cursor moves meant for a terminal.
// eslint-disable-next-line no-control-regex
const ansiSequences = /\u001b(?:\[[0-?]*[ -/]*[@-~]|\][^\u0007\u001b]*(?:\u0007|\u001b\\)|[@-Z\\-_])/g;

export function plainOutput(output: string): string {
  return output.replace(ansiSequences, "").replace(/\r\n/g, "\n").replace(/^.*\r(?!\n)/gm, "");
}
