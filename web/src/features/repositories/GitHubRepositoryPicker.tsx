import { useState } from "react";
import type { GitHubRepository } from "../../api/repositories";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { CheckIcon, PlusIcon, SearchIcon } from "../../ui/icons";
import { Spinner } from "../../ui/Spinner";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";
import { useGitHubRepositories, useRegisterRepository, useRepositories } from "./repositoryQueries";

export function GitHubRepositoryPicker() {
  const gitHub = useGitHubRepositories();
  const [search, setSearch] = useState("");

  if (gitHub.isPending) {
    return (
      <section className={`${cardClasses} flex items-center gap-3 p-4 text-sm text-muted`}>
        <Spinner label="Loading GitHub repositories" />
        Loading your GitHub repositories…
      </section>
    );
  }

  if (gitHub.error) {
    return (
      <section className={`${cardClasses} p-4`}>
        <ErrorMessage error={gitHub.error} />
      </section>
    );
  }

  if (!gitHub.data.hasToken) {
    return (
      <p className={`${cardClasses} p-4 text-sm text-muted`}>
        Set a GitHub token on the runner to pick repositories from GitHub here.
      </p>
    );
  }

  const term = search.trim().toLowerCase();
  const matching = gitHub.data.repositories.filter((repository) => repository.fullName.toLowerCase().includes(term));

  return (
    <section className={`${cardClasses} flex flex-col gap-3 p-4`}>
      <div className="flex items-baseline justify-between gap-3">
        <h2 className={sectionLabelClasses}>From GitHub</h2>
        <span className="text-xs text-muted">{gitHub.data.repositories.length} repositories</span>
      </div>
      <label htmlFor="github-search" className="sr-only">
        Search GitHub repositories
      </label>
      <div className="relative">
        <span className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-muted">
          <SearchIcon />
        </span>
        <input
          id="github-search"
          type="search"
          value={search}
          onChange={(event) => { setSearch(event.target.value); }}
          placeholder="Search your repositories"
          autoCapitalize="none"
          autoComplete="off"
          spellCheck={false}
          className={`${inputClasses} pl-10`}
        />
      </div>
      {matching.length === 0 ? (
        <p className="py-6 text-center text-sm text-muted">No repositories match.</p>
      ) : (
        <ul className="-mx-4 -mb-4 flex max-h-96 flex-col divide-y divide-line/70 overflow-y-auto border-t border-line/70">
          {matching.map((repository) => (
            <GitHubRepositoryItem key={repository.fullName} repository={repository} />
          ))}
        </ul>
      )}
    </section>
  );
}

function GitHubRepositoryItem({ repository }: { readonly repository: GitHubRepository }) {
  const registration = useRegisterRepository();
  const added = repository.repositoryId !== null;
  const addedName = useRepositories().data?.find((registered) => registered.id === repository.repositoryId)?.name;

  return (
    <li className="flex items-center justify-between gap-3 px-4 py-3">
      <div className="min-w-0">
        <div className="flex flex-wrap items-center gap-2">
          <p className="truncate text-sm font-medium">{repository.fullName}</p>
          {repository.isPrivate && <Tag>Private</Tag>}
          {!repository.canPush && <Tag>Read only</Tag>}
        </div>
        {repository.description && <p className="mt-0.5 truncate text-xs text-muted">{repository.description}</p>}
        <ErrorMessage error={registration.error} />
      </div>
      {added ? (
        <span
          role="img"
          aria-label={`${repository.fullName} is added`}
          className="inline-flex min-h-10 shrink-0 items-center gap-1.5 px-3 text-sm font-medium text-success"
        >
          <CheckIcon />
          {addedName && addedName !== repository.name ? `Added as ${addedName}` : "Added"}
        </span>
      ) : (
        <Button
          size="compact"
          aria-label={`Add ${repository.fullName}`}
          disabled={registration.isPending}
          onClick={() => { registration.mutate({ name: repository.name, cloneUrl: repository.cloneUrl }); }}
        >
          <PlusIcon />
          {registration.isPending ? "Adding…" : "Add"}
        </Button>
      )}
    </li>
  );
}

function Tag({ children }: { readonly children: string }) {
  return <span className="rounded-full border border-line bg-raised px-2 py-0.5 text-[11px] font-medium text-muted">{children}</span>;
}
