import { useState } from "react";
import { Link } from "react-router";
import { sessionBranch, type Session } from "../../api/sessions";
import { ChevronRightIcon } from "../../ui/icons";
import { sectionLabelClasses } from "../../ui/styles";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { useRepositories } from "../repositories/repositoryQueries";
import { byAttentionThenNewest, byMostRecentlyEnded, hasEnded } from "./sessionLifecycle";
import { SessionList } from "./SessionList";
import { useSessions } from "./sessionQueries";
import { SessionStateBadge } from "./SessionStateBadge";
import { StartSessionForm } from "./StartSessionForm";
import { useRepositoryNames } from "./useRepositoryNames";

export function SessionsPage() {
  const [movedSessionId, setMovedSessionId] = useState<string | null>(null);
  const sessions = useSessions();
  const repositories = useRepositories();
  const repositoryNames = useRepositoryNames(repositories.data);
  const now = new Date(sessions.dataUpdatedAt);
  const active = sessions.data?.filter((session) => !hasEnded(session)).sort(byAttentionThenNewest) ?? [];
  const ended = sessions.data?.filter(hasEnded).sort(byMostRecentlyEnded) ?? [];

  return (
    <>
      <PageHeading title="Sessions" description="Claude Code on your server, from anywhere." />
      <div className="grid gap-6 xl:grid-cols-[22rem_minmax(0,1fr)] xl:items-start">
        <div className="xl:sticky xl:top-7">{repositories.data && <StartSessionForm repositories={repositories.data} />}</div>
        <div className="flex min-w-0 flex-col gap-6">
          <ErrorMessage error={sessions.error ?? repositories.error} />
          {active[0] && <ContinueCard session={active[0]} repositoryName={repositoryNames.get(active[0].repositoryId)} />}
          {sessions.data && (active.length > 0 || ended.length === 0) && (
            <SessionList
              sessions={active}
              repositoryNames={repositoryNames}
              now={now}
              focusedSessionId={movedSessionId}
              onStartOrStop={setMovedSessionId}
            />
          )}
          {ended.length > 0 && (
            <section aria-labelledby="ended-sessions" className="flex flex-col gap-3">
              <h2 id="ended-sessions" className="font-mono text-[11px] font-medium tracking-[0.14em] text-muted uppercase">
                Earlier
              </h2>
              <SessionList
                sessions={ended}
                repositoryNames={repositoryNames}
                now={now}
                focusedSessionId={movedSessionId}
                onStartOrStop={setMovedSessionId}
              />
            </section>
          )}
        </div>
      </div>
    </>
  );
}

// The session that needs you, or else the newest one still going: where you most likely carry on.
function ContinueCard({ session, repositoryName }: { readonly session: Session; readonly repositoryName: string | undefined }) {
  return (
    <section aria-labelledby="continue" className="flex flex-col gap-3">
      <h2 id="continue" className={sectionLabelClasses}>
        Continue where you left off
      </h2>
      <Link
        to={`/sessions/${session.id}`}
        className="group flex items-center gap-6 rounded-lg border border-line bg-surface px-6 py-5 transition-colors hover:border-muted/60"
      >
        <div className="flex min-w-0 flex-1 flex-col gap-2">
          <div className="flex flex-wrap items-center gap-3">
            <SessionStateBadge session={session} />
            <span className="truncate font-mono text-xs text-muted">
              {repositoryName ?? "Unknown repository"} · {sessionBranch(session.id)}
            </span>
          </div>
          <p className="truncate text-lg font-semibold tracking-tight">{session.name ?? repositoryName ?? "Session"}</p>
        </div>
        <span className="inline-flex min-h-11 shrink-0 items-center gap-2 rounded-md border border-line px-4 text-sm font-medium transition-colors group-hover:border-muted">
          Open
          <ChevronRightIcon />
        </span>
      </Link>
    </section>
  );
}
