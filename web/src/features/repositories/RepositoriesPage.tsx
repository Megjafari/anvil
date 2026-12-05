import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { GitHubRepositoryPicker } from "./GitHubRepositoryPicker";
import { RepositoryForm } from "./RepositoryForm";
import { RepositoryList } from "./RepositoryList";
import { useRepositories } from "./repositoryQueries";

export function RepositoriesPage() {
  const repositories = useRepositories();

  return (
    <>
      <PageHeading title="Repositories" description="What sessions can check out and work on." />
      <div className="flex flex-col gap-6">
        <GitHubRepositoryPicker />
        <RepositoryForm />
        <ErrorMessage error={repositories.error} />
        {repositories.data && <RepositoryList repositories={repositories.data} />}
      </div>
    </>
  );
}
