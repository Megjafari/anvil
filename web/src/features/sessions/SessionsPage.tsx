import { useState } from "react";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { useRepositories } from "../repositories/repositoryQueries";
import { byAttentionThenNewest, byMostRecentlyEnded, hasEnded } from "./sessionLifecycle";
import { SessionList } from "./SessionList";
import { useSessions } from "./sessionQueries";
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
              <h2 id="ended-sessions" className="text-sm font-medium text-muted">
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
