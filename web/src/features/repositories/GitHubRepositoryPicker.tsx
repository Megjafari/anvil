import { useState } from "react";
import type { GitHubRepository } from "../../api/repositories";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { Spinner } from "../../ui/Spinner";
import { useGitHubRepositories, useRegisterRepository } from "./repositoryQueries";

export function GitHubRepositoryPicker() {
  const gitHub = useGitHubRepositories();
  const [search, setSearch] = useState("");

  if (gitHub.isPending) {
    return (
      <section className="flex items-center gap-3 rounded-xl border border-line bg-surface p-4 text-sm text-muted">
        <Spinner label="Loading GitHub repositories" />
        Loading your GitHub repositories…
      </section>
    );
  }

  if (gitHub.error) {
    return (
      <section className="rounded-xl border border-line bg-surface p-4">
        <ErrorMessage error={gitHub.error} />
      </section>
    );
  }

  if (!gitHub.data.hasToken) {
    return (
      <p className="rounded-xl border border-line bg-surface p-4 text-sm text-muted">
        Set a GitHub token on the runner to pick repositories from GitHub here.
      </p>
    );
  }

  const term = search.trim().toLowerCase();
  const matching = gitHub.data.repositories.filter((repository) => repository.fullName.toLowerCase().includes(term));

  return (
    <section className="flex flex-col gap-3 rounded-xl border border-line bg-surface p-4">
      <h2 className="font-medium">From GitHub</h2>
      <label htmlFor="github-search" className="sr-only">
        Search GitHub repositories
      </label>
      <input
        id="github-search"
        type="search"
        value={search}
        onChange={(event) => { setSearch(event.target.value); }}
        placeholder="Search your repositories"
        autoCapitalize="none"
        autoComplete="off"
        spellCheck={false}
        className="min-h-11 w-full rounded-lg border border-line bg-canvas px-3 text-base text-ink placeholder:text-muted/60 focus:border-accent focus:outline-none sm:text-sm"
      />
      {matching.length === 0 ? (
        <p className="text-sm text-muted">No repositories match.</p>
      ) : (
        <ul className="flex max-h-96 flex-col divide-y divide-line overflow-y-auto">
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

  return (
    <li className="flex items-center justify-between gap-3 py-3">
      <div className="min-w-0">
        <div className="flex flex-wrap items-center gap-2">
          <p className="truncate font-medium">{repository.fullName}</p>
          {repository.isPrivate && <Tag>Private</Tag>}
          {!repository.canPush && <Tag>Read only</Tag>}
        </div>
        {repository.description && <p className="truncate text-xs text-muted">{repository.description}</p>}
        <ErrorMessage error={registration.error} />
      </div>
      <Button
        aria-label={added ? `${repository.fullName} is added` : `Add ${repository.fullName}`}
        disabled={added || registration.isPending}
        onClick={() => { registration.mutate({ name: repository.name, cloneUrl: repository.cloneUrl }); }}
      >
        {added ? "Added" : registration.isPending ? "Adding…" : "Add"}
      </Button>
    </li>
  );
}

function Tag({ children }: { readonly children: string }) {
  return <span className="rounded-full bg-raised px-2 py-0.5 text-xs text-muted">{children}</span>;
}
