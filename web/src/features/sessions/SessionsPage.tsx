import type { Session } from "../../api/sessions";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { useRepositories } from "../repositories/repositoryQueries";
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
      <PageHeading title="Sessions" />
      <div className="flex flex-col gap-6">
        {repositories.data && <StartSessionForm repositories={repositories.data} />}
        <ErrorMessage error={sessions.error ?? repositories.error} />
        {sessions.data && (
          <SessionList sessions={newestFirst(sessions.data)} repositoryNames={repositoryNames} now={new Date(sessions.dataUpdatedAt)} />
        )}
      </div>
    </>
  );
}

function newestFirst(sessions: readonly Session[]): Session[] {
  return [...sessions].sort((left, right) => right.createdAt.localeCompare(left.createdAt));
}
