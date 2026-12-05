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
      <div className="flex flex-col gap-6">
        {repositories.data && <StartSessionForm repositories={repositories.data} />}
        <ErrorMessage error={sessions.error ?? repositories.error} />
        {sessions.data && (
          <SessionList
            sessions={[...sessions.data].sort(byAttentionThenNewest)}
            repositoryNames={repositoryNames}
            now={new Date(sessions.dataUpdatedAt)}
          />
        )}
      </div>
    </>
  );
}
