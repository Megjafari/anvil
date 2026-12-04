import type { Repository } from "../../api/repositories";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { useRemoveRepository } from "./repositoryQueries";

interface RepositoryListProps {
  readonly repositories: readonly Repository[];
}

export function RepositoryList({ repositories }: RepositoryListProps) {
  if (repositories.length === 0) {
    return <EmptyState title="No repositories yet">Add one to start a session against it.</EmptyState>;
  }

  return (
    <ul className="flex flex-col gap-3">
      {repositories.map((repository) => (
        <RepositoryItem key={repository.id} repository={repository} />
      ))}
    </ul>
  );
}

function RepositoryItem({ repository }: { readonly repository: Repository }) {
  const removal = useRemoveRepository();

  return (
    <li className="flex flex-col gap-3 rounded-xl border border-line bg-surface p-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        <p className="font-medium">{repository.name}</p>
        <p className="truncate font-mono text-xs text-muted">{repository.cloneUrl}</p>
        <div className="mt-2">
          <ErrorMessage error={removal.error} />
        </div>
      </div>
      <ConfirmButton
        confirmLabel="Remove"
        disabled={removal.isPending}
        onConfirm={() => { removal.mutate(repository.id); }}
      >
        Remove
      </ConfirmButton>
    </li>
  );
}
