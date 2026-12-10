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
      <div className="grid gap-6 xl:grid-cols-2 xl:items-start">
        <div className="flex min-w-0 flex-col gap-6 xl:order-2">
          <GitHubRepositoryPicker />
          <RepositoryForm />
        </div>
        <div className="flex min-w-0 flex-col gap-6">
          <ErrorMessage error={repositories.error} />
          {repositories.data && <RepositoryList repositories={repositories.data} />}
        </div>
      </div>
    </>
  );
}
