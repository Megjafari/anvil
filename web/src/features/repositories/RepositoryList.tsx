import type { Repository } from "../../api/repositories";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { TrashIcon } from "../../ui/icons";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";
import { useRemoveRepository } from "./repositoryQueries";

interface RepositoryListProps {
  readonly repositories: readonly Repository[];
}

export function RepositoryList({ repositories }: RepositoryListProps) {
  if (repositories.length === 0) {
    return <EmptyState title="No repositories yet">Add one to start a session against it.</EmptyState>;
  }

  return (
    <section className="flex flex-col gap-2">
      <h2 className={`${sectionLabelClasses} px-1`}>Added</h2>
      <ul className={`${cardClasses} flex flex-col divide-y divide-line/70 overflow-hidden`}>
        {repositories.map((repository) => (
          <RepositoryItem key={repository.id} repository={repository} />
        ))}
      </ul>
    </section>
  );
}

function RepositoryItem({ repository }: { readonly repository: Repository }) {
  const removal = useRemoveRepository();

  return (
    <li className="flex flex-col gap-2 py-3 pr-2 pl-4">
      <div className="flex items-center justify-between gap-3">
        <div className="min-w-0">
          <p className="truncate text-sm font-medium">{repository.name}</p>
          <p className="mt-0.5 truncate font-mono text-xs text-muted">{repository.cloneUrl}</p>
        </div>
        <ConfirmButton
          quiet
          confirmLabel="Remove"
          disabled={removal.isPending}
          onConfirm={() => { removal.mutate(repository.id); }}
        >
          <TrashIcon />
          Remove
        </ConfirmButton>
      </div>
      <ErrorMessage error={removal.error} />
    </li>
  );
}
