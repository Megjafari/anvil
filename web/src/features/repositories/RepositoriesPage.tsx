import { ErrorMessage } from "../../ui/ErrorMessage";
import { PageHeading } from "../../ui/PageHeading";
import { RepositoryForm } from "./RepositoryForm";
import { RepositoryList } from "./RepositoryList";
import { useRepositories } from "./repositoryQueries";

export function RepositoriesPage() {
  const repositories = useRepositories();

  return (
    <>
      <PageHeading title="Repositories" />
      <div className="flex flex-col gap-6">
        <RepositoryForm />
        <ErrorMessage error={repositories.error} />
        {repositories.data && <RepositoryList repositories={repositories.data} />}
      </div>
    </>
  );
}
