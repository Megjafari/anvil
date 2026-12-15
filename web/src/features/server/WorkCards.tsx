import { useQueries } from "@tanstack/react-query";
import { Link } from "react-router";
import type { Run } from "../../api/runs";
import { listRuns } from "../../api/runs";
import { fetchPullRequest, type PullRequest, type Session } from "../../api/sessions";
import { EmptyState } from "../../ui/EmptyState";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";

// Each pull request is a question to GitHub through the runner, so only the newest sessions are asked.
const sessionsAskedForPullRequests = 10;
const refreshIntervalMs = 30_000;

const checkTone: Record<PullRequest["checks"], string> = {
  Passing: "bg-success",
  Failing: "bg-danger",
  Pending: "bg-accent",
  None: "bg-muted",
  Unknown: "bg-muted",
};

interface WorkCardsProps {
  readonly sessions: readonly Session[];
  readonly nameOf: (session: Session) => string;
  readonly now: Date;
}

export function PullRequestsCard({ sessions, nameOf }: Omit<WorkCardsProps, "now">) {
  const asked = [...sessions].sort((left, right) => right.createdAt.localeCompare(left.createdAt)).slice(0, sessionsAskedForPullRequests);
  const pullRequests = useQueries({
    queries: asked.map((session) => ({
      queryKey: ["sessions", session.id, "pull-request"],
      queryFn: ({ signal }: { signal: AbortSignal }) => fetchPullRequest(session.id, signal),
      refetchInterval: refreshIntervalMs,
    })),
  });
  const found = asked.flatMap((session, index) => {
    const pullRequest = pullRequests[index]?.data;
    return pullRequest ? [{ session, pullRequest }] : [];
  });

  return (
    <section aria-labelledby="pull-requests" className={`${cardClasses} flex flex-col gap-3 p-5`}>
      <h2 id="pull-requests" className={sectionLabelClasses}>
        Pull requests
      </h2>
      {found.length === 0 ? (
        <EmptyState title="No pull requests from your sessions yet" />
      ) : (
        <ul className="divide-y divide-line">
          {found.map(({ session, pullRequest }) => (
            <li key={session.id} className="flex items-center gap-3 py-2.5">
              <a href={pullRequest.url} target="_blank" rel="noreferrer" className="flex min-w-0 flex-1 flex-col gap-0.5 hover:underline">
                <span className="truncate text-sm font-medium">{pullRequest.title}</span>
                <span className="truncate font-mono text-xs text-muted">
                  {nameOf(session)} · #{pullRequest.number} · {pullRequest.state}
                </span>
              </a>
              <span className="flex shrink-0 items-center gap-1.5 font-mono text-xs text-muted">
                <span aria-hidden="true" className={`size-2 rounded-full ${checkTone[pullRequest.checks]}`} />
                {pullRequest.checks}
              </span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function outcome(run: Run): { readonly label: string; readonly tone: string } {
  if (run.state === "Running") {
    return { label: "running", tone: "bg-accent" };
  }

  if (run.state === "Interrupted") {
    return { label: "interrupted", tone: "bg-muted" };
  }

  return run.exitCode === 0 ? { label: "passed", tone: "bg-success" } : { label: "failed", tone: "bg-danger" };
}

function seconds(run: Run): string {
  return run.finishedAt ? ` · ${String(Math.round((Date.parse(run.finishedAt) - Date.parse(run.startedAt)) / 1000))} s` : "";
}

// Runs live in each session, so only running sessions can tell theirs.
export function RunsCard({ sessions, nameOf, now }: WorkCardsProps) {
  const running = sessions.filter((session) => session.state === "Running");
  const runs = useQueries({
    queries: running.map((session) => ({
      queryKey: ["runs", session.id],
      queryFn: ({ signal }: { signal: AbortSignal }) => listRuns(session.id, signal),
      refetchInterval: refreshIntervalMs,
    })),
  });
  const all = running
    .flatMap((session, index) => (runs[index]?.data ?? []).map((run) => ({ session, run })))
    .sort((left, right) => right.run.startedAt.localeCompare(left.run.startedAt));
  const today = all.filter(({ run }) => new Date(run.startedAt).toDateString() === now.toDateString());
  const passed = today.filter(({ run }) => run.state === "Finished" && run.exitCode === 0).length;
  const failed = today.filter(({ run }) => run.state === "Finished" && run.exitCode !== 0).length;

  return (
    <section aria-labelledby="latest-runs" className={`${cardClasses} flex flex-col gap-3 p-5`}>
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="latest-runs" className={sectionLabelClasses}>
          Latest runs
        </h2>
        <p className="font-mono text-xs text-muted">
          <span className="text-ink">{today.length}</span> today · {passed} passed · {failed} failed
        </p>
      </div>
      {all.length === 0 ? (
        <EmptyState title="No build or test has run in a running session" />
      ) : (
        <ul className="divide-y divide-line">
          {all.slice(0, 6).map(({ session, run }) => {
            const result = outcome(run);
            return (
              <li key={`${session.id}-${run.id}`}>
                <Link to={`/sessions/${session.id}/runs`} className="flex items-center gap-3 py-2.5 hover:underline">
                  <span aria-hidden="true" className={`size-2 shrink-0 rounded-full ${result.tone}`} />
                  <span className="min-w-0 flex-1 truncate text-sm">
                    <span className="font-medium">{run.name}</span>
                    <span className="text-muted"> · {nameOf(session)}</span>
                  </span>
                  <span className="shrink-0 font-mono text-xs text-muted">
                    {result.label}
                    {seconds(run)}
                  </span>
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
