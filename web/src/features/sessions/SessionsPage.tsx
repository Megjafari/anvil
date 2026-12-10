import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { useRepositories } from "../repositories/repositoryQueries";
import { byAttentionThenNewest } from "./sessionLifecycle";
import { SessionList } from "./SessionList";
import { useSessions } from "./sessionQueries";
import { StartSessionForm } from "./StartSessionForm";
import { useRepositoryNames } from "./useRepositoryNames";

export function SessionsPage() {
  const sessions = useSessions();
  const repositories = useRepositories();
  const repositoryNames = useRepositoryNames(repositories.data);

  return (
    <>
      <PageHeading title="Sessions" description="Claude Code on your server, from anywhere." />
      <div className="grid gap-6 xl:grid-cols-[22rem_minmax(0,1fr)] xl:items-start">
        <div className="xl:sticky xl:top-7">{repositories.data && <StartSessionForm repositories={repositories.data} />}</div>
        <div className="flex min-w-0 flex-col gap-6">
          <ErrorMessage error={sessions.error ?? repositories.error} />
          {sessions.data && (
            <SessionList
              sessions={[...sessions.data].sort(byAttentionThenNewest)}
              repositoryNames={repositoryNames}
              now={new Date(sessions.dataUpdatedAt)}
            />
          )}
        </div>
      </div>
    </>
  );
}
