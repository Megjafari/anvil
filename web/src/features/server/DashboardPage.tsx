import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link } from "react-router";
import { fetchServerUsage, listContainers, removeContainer, type SessionContainer } from "../../api/server";
import { shortSessionId, type Session } from "../../api/sessions";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { formatAge } from "../../ui/formatAge";
import { TrashIcon } from "../../ui/icons";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { EmptyState } from "../../ui/EmptyState";
import { PageHeading } from "../../ui/PageHeading";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";
import { useRepositories } from "../repositories/repositoryQueries";
import { countNeedingAttention, hasEnded } from "../sessions/sessionLifecycle";
import { ContributionsCard } from "./ContributionsCard";
import { PullRequestsCard, RunsCard } from "./WorkCards";
import { useSessions } from "../sessions/sessionQueries";
import { useRepositoryNames } from "../sessions/useRepositoryNames";

// Each reading takes the runner about a second, sampling every running session.
const refreshIntervalMs = 10_000;

export function DashboardPage() {
  const usage = useQuery({
    queryKey: ["server"],
    queryFn: ({ signal }) => fetchServerUsage(signal),
    refetchInterval: refreshIntervalMs,
  });
  const sessions = useSessions();
  const repositoryNames = useRepositoryNames(useRepositories().data);
  const server = usage.data;
  const containers = useQuery({
    queryKey: containersKey,
    queryFn: ({ signal }) => listContainers(signal),
    refetchInterval: refreshIntervalMs,
  });
  const nameOf = (sessionId: string) => {
    const session = sessions.data?.find((candidate) => candidate.id === sessionId);
    return session?.name ?? (session && repositoryNames.get(session.repositoryId)) ?? "Unknown session";
  };

  return (
    <>
      <PageHeading title="Dashboard" description="Your sessions and what your server uses, every 10 seconds." />
      <div className="flex flex-col gap-6">
        {sessions.data && <SessionCounts sessions={sessions.data} />}
        <ErrorMessage error={usage.error} />
        {server && (
          <>
            <ul className="grid grid-cols-3 gap-2 sm:gap-3">
              <Gauge
                label="CPU"
                used={server.loadAverage}
                total={server.cpuCount}
                detail={`Load ${server.loadAverage.toFixed(2)} on ${String(server.cpuCount)} cores`}
              />
              <Gauge
                label="Memory"
                used={server.memoryTotalBytes - server.memoryAvailableBytes}
                total={server.memoryTotalBytes}
                detail={`${formatBytes(server.memoryTotalBytes - server.memoryAvailableBytes)} of ${formatBytes(server.memoryTotalBytes)}`}
              />
              <Gauge
                label="Disk"
                used={server.diskTotalBytes - server.diskFreeBytes}
                total={server.diskTotalBytes}
                detail={`${formatBytes(server.diskTotalBytes - server.diskFreeBytes)} of ${formatBytes(server.diskTotalBytes)}`}
              />
            </ul>
            <section aria-labelledby="session-usage" className="flex flex-col gap-3">
              <h2 id="session-usage" className="font-mono text-[11px] font-medium tracking-[0.14em] text-muted uppercase">
                Running sessions
              </h2>
              {server.sessions.length === 0 ? (
                <EmptyState title="No session is running" />
              ) : (
                <ul className={`${cardClasses} divide-y divide-line/70`}>
                  {[...server.sessions]
                    .sort((left, right) => right.memoryBytes - left.memoryBytes)
                    .map((usage) => {
                      const name = nameOf(usage.id);
                      return (
                        <li key={usage.id} className="flex items-center justify-between gap-4 px-4 py-3 text-sm">
                          <Link to={`/sessions/${usage.id}`} className="min-w-0 truncate font-medium hover:underline">
                            {name}
                          </Link>
                          <span className="shrink-0 text-muted tabular-nums">
                            {usage.cpuPercent.toFixed(0)}% CPU · {formatBytes(usage.memoryBytes)}
                          </span>
                        </li>
                      );
                    })}
                </ul>
              )}
            </section>
          </>
        )}
        {sessions.data && (
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
            <PullRequestsCard sessions={sessions.data} nameOf={(session) => nameOf(session.id)} />
            <RunsCard sessions={sessions.data} nameOf={(session) => nameOf(session.id)} now={new Date(sessions.dataUpdatedAt)} />
          </div>
        )}
        <ContributionsCard />
        <section aria-labelledby="containers" className="flex flex-col gap-3">
          <h2 id="containers" className="font-mono text-[11px] font-medium tracking-[0.14em] text-muted uppercase">
            Containers
          </h2>
          <ErrorMessage error={containers.error} />
          {containers.data?.length === 0 && <EmptyState title="The runner keeps no containers" />}
          {containers.data && containers.data.length > 0 && (
            <ul className={`${cardClasses} divide-y divide-line/70`}>
              {containers.data.map((container) => (
                <ContainerRow
                  key={container.sessionId}
                  container={container}
                  name={nameOf(container.sessionId)}
                  now={new Date(containers.dataUpdatedAt)}
                />
              ))}
            </ul>
          )}
        </section>
      </div>
    </>
  );
}

const containersKey = ["server", "containers"];

interface ContainerRowProps {
  readonly container: SessionContainer;
  readonly name: string;
  readonly now: Date;
}

function ContainerRow({ container, name, now }: ContainerRowProps) {
  const queryClient = useQueryClient();
  const remove = useMutation({
    mutationFn: () => removeContainer(container.sessionId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: containersKey }),
  });
  const age = container.createdAt ? ` · created ${formatAge(container.createdAt, now)}` : "";

  return (
    <li className="flex flex-col gap-2 px-4 py-3 text-sm">
      <div className="flex items-center justify-between gap-4">
        <div className="flex min-w-0 flex-col gap-0.5">
          {container.isKnown ? (
            <Link to={`/sessions/${container.sessionId}`} className="truncate font-medium hover:underline">
              {name}
            </Link>
          ) : (
            <p className="truncate font-medium text-attention">Unknown to Anvil</p>
          )}
          <p className="truncate text-xs text-muted">
            <span className="font-mono">{shortSessionId(container.sessionId)}</span> · {container.state}
            {age}
          </p>
        </div>
        {!container.isKnown && (
          <ConfirmButton quiet confirmLabel="Remove container and its work" disabled={remove.isPending} onConfirm={() => { remove.mutate(); }}>
            <TrashIcon />
            Remove
          </ConfirmButton>
        )}
      </div>
      <ErrorMessage error={remove.error} />
    </li>
  );
}

function SessionCounts({ sessions }: { readonly sessions: readonly Session[] }) {
  const waiting = countNeedingAttention(sessions);
  const counts = [
    { label: "Needs you", value: waiting, highlight: waiting > 0 },
    { label: "Running", value: sessions.filter((session) => session.state === "Running").length, highlight: false },
    { label: "Stopped", value: sessions.filter(hasEnded).length, highlight: false },
  ];

  return (
    <ul className="grid grid-cols-3 gap-2 sm:gap-3">
      {counts.map((count) => (
        <li key={count.label}>
          <Link to="/sessions" className={`${cardClasses} flex h-full flex-col gap-2 p-3 transition-colors hover:border-muted/60 sm:p-5`}>
            <span className={`${sectionLabelClasses} text-[10px] sm:text-[11px]`}>{count.label}</span>
            <span className={`font-mono text-2xl font-medium tabular-nums sm:text-3xl ${count.highlight ? "text-accent" : ""}`}>{count.value}</span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

interface GaugeProps {
  readonly label: string;
  readonly used: number;
  readonly total: number;
  readonly detail: string;
}

function Gauge({ label, used, total, detail }: GaugeProps) {
  const percent = total > 0 ? Math.min(100, Math.round((used / total) * 100)) : 0;
  const tone = percent >= 85 ? "bg-danger" : percent >= 70 ? "bg-accent" : "bg-ink";

  return (
    <li className={`${cardClasses} flex flex-col gap-2 p-3 sm:gap-3 sm:p-5`}>
      <div className="flex flex-wrap items-baseline justify-between gap-x-2">
        <p className={`${sectionLabelClasses} text-[10px] sm:text-[11px]`}>{label}</p>
        <p className="font-mono text-lg font-medium tabular-nums sm:text-2xl">
          {percent}
          <span className="text-sm text-muted">%</span>
        </p>
      </div>
      <div
        role="meter"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent}
        aria-valuetext={detail}
        className="h-1.5 overflow-hidden rounded-full bg-raised"
      >
        <div className={`h-full rounded-full ${tone}`} style={{ width: `${String(percent)}%` }} />
      </div>
      <p className="font-mono text-[10px] text-muted tabular-nums sm:text-xs">{detail}</p>
    </li>
  );
}

export function formatBytes(bytes: number): string {
  return bytes >= 1e9 ? `${(bytes / 1e9).toFixed(1)} GB` : `${String(Math.round(bytes / 1e6))} MB`;
}
