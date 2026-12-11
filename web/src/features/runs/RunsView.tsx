import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link } from "react-router";
import type { Repository } from "../../api/repositories";
import { fetchRun, listRuns, startRun, stopRun, type Run, type RunKind } from "../../api/runs";
import { Button } from "../../ui/Button";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { formatAge } from "../../ui/formatAge";
import { PlayIcon, StopIcon } from "../../ui/icons";
import { Spinner } from "../../ui/Spinner";
import { PreviewPanel } from "../preview/PreviewPanel";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";
import { describeRun, formatDuration, plainOutput } from "./formatRun";

const refreshIntervalMs = 1_500;

const toneClasses = { muted: "text-muted", success: "text-success", danger: "text-danger", ink: "text-ink" } as const;

interface RunsViewProps {
  readonly sessionId: string;
  readonly repository: Repository | undefined;
}

export function RunsView({ sessionId, repository }: RunsViewProps) {
  const queryClient = useQueryClient();
  const [chosenId, setChosenId] = useState<string | null>(null);
  const runs = useQuery({
    queryKey: ["runs", sessionId],
    queryFn: ({ signal }) => listRuns(sessionId, signal),
    refetchInterval: ({ state }) => (state.data?.some((run) => run.state === "Running") ? refreshIntervalMs : false),
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ["runs", sessionId] });
  const start = useMutation({
    mutationFn: (kind: RunKind) => startRun(sessionId, kind),
    onSuccess: ({ id }) => {
      setChosenId(id);
      return refresh();
    },
  });

  const shown = runs.data?.find((run) => run.id === chosenId) ?? runs.data?.[0];
  const busy = start.isPending || (runs.data?.some((run) => run.state === "Running") ?? false);
  const commands = [
    { kind: "Build", command: repository?.buildCommand },
    { kind: "Test", command: repository?.testCommand },
  ] as const;

  return (
    <main className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto overscroll-contain p-3">
      <PreviewPanel sessionId={sessionId} />
      <div className="flex flex-wrap gap-2">
        {commands.map(({ kind, command }) => (
          <Button key={kind} title={command ?? undefined} disabled={busy || !command} onClick={() => { start.mutate(kind); }}>
            <PlayIcon />
            {kind}
          </Button>
        ))}
      </div>
      {repository && (!repository.buildCommand || !repository.testCommand) && (
        <p className="text-sm text-muted">
          {repository.buildCommand ? "No test command yet." : repository.testCommand ? "No build command yet." : "No commands yet."}{" "}
          <Link to="/repositories" className="text-accent underline underline-offset-4">
            Edit the repository
          </Link>{" "}
          to set one.
        </p>
      )}
      <ErrorMessage error={start.error ?? runs.error} />
      {runs.isPending && <Spinner label="Loading runs" />}
      {runs.data?.length === 0 && <EmptyState title="No runs yet">Build or test what Claude changed, without leaving the session.</EmptyState>}
      {shown && <RunDetails key={shown.id} sessionId={sessionId} run={shown} onStopped={refresh} />}
      {runs.data && runs.data.length > 1 && (
        <section aria-labelledby="recent-runs" className={`${cardClasses} shrink-0 overflow-hidden`}>
          <h2 id="recent-runs" className={`${sectionLabelClasses} px-3 pt-3 pb-2`}>
            Recent runs
          </h2>
          <ul className="divide-y divide-line/70 border-t border-line/70">
            {runs.data.map((run) => (
              <li key={run.id}>
                <button
                  type="button"
                  aria-pressed={run.id === shown?.id}
                  onClick={() => { setChosenId(run.id); }}
                  className="flex min-h-11 w-full items-center justify-between gap-3 px-3 text-left text-sm hover:bg-raised/60 aria-pressed:bg-raised"
                >
                  <span className="font-medium">{run.name}</span>
                  <span className="flex items-center gap-3 text-xs text-muted">
                    <span className={toneClasses[describeRun(run).tone]}>{describeRun(run).label}</span>
                    {formatAge(run.startedAt, new Date(runs.dataUpdatedAt))}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}
    </main>
  );
}

interface RunDetailsProps {
  readonly sessionId: string;
  readonly run: Run;
  readonly onStopped: () => Promise<void>;
}

function RunDetails({ sessionId, run: listed, onStopped }: RunDetailsProps) {
  const details = useQuery({
    queryKey: ["run", sessionId, listed.id],
    queryFn: ({ signal }) => fetchRun(sessionId, listed.id, signal),
    refetchInterval: ({ state }) => (state.data?.run.state === "Running" ? refreshIntervalMs : false),
  });
  const stop = useMutation({
    mutationFn: () => stopRun(sessionId, listed.id),
    onSuccess: () => Promise.all([details.refetch(), onStopped()]),
  });
  const run = details.data?.run ?? listed;
  const status = describeRun(run);
  const elapsed = (run.finishedAt ? Date.parse(run.finishedAt) : details.dataUpdatedAt) - Date.parse(run.startedAt);
  const output = details.data && plainOutput(details.data.output);

  // Follows the output while you are at its end, like a terminal.
  const log = useRef<HTMLPreElement>(null);
  const following = useRef(true);
  useEffect(() => {
    if (log.current && following.current) {
      log.current.scrollTop = log.current.scrollHeight;
    }
  }, [output]);

  return (
    <section aria-label={`${run.name} run`} className={`${cardClasses} flex shrink-0 flex-col overflow-hidden`}>
      <div className="flex items-center justify-between gap-3 px-3 py-2">
        <div className="min-w-0">
          <p role="status" className="flex flex-wrap items-center gap-x-2 text-sm">
            <span className="font-medium">{run.name}</span>
            <span className={toneClasses[status.tone]}>{status.label}</span>
            {run.state !== "Interrupted" && elapsed > 0 && <span className="text-muted">{formatDuration(elapsed)}</span>}
          </p>
          <p className="truncate font-mono text-xs text-muted">{run.command}</p>
        </div>
        {run.state === "Running" && (
          <Button variant="danger" size="compact" disabled={stop.isPending} onClick={() => { stop.mutate(); }}>
            <StopIcon />
            {stop.isPending ? "Stopping…" : "Stop"}
          </Button>
        )}
      </div>
      {(details.error ?? stop.error) && (
        <div className="px-3 pb-2">
          <ErrorMessage error={details.error ?? stop.error} />
        </div>
      )}
      {details.data?.isTruncated && <p className="border-t border-line/70 px-3 py-2 text-xs text-muted">Only the end of the output is shown.</p>}
      <pre
        ref={log}
        tabIndex={0}
        aria-label={`${run.name} output`}
        onScroll={({ currentTarget }) => {
          following.current = currentTarget.scrollHeight - currentTarget.scrollTop - currentTarget.clientHeight < 24;
        }}
        className="max-h-[60dvh] min-h-24 overflow-auto border-t border-line/70 bg-canvas px-3 py-2 font-mono text-xs leading-5 whitespace-pre-wrap break-words"
      >
        {output === undefined ? "" : output || (run.state === "Running" ? "Waiting for output…" : "No output.")}
      </pre>
    </section>
  );
}
