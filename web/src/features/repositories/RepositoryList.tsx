import { useState, type SubmitEvent } from "react";
import { ApiError } from "../../api/http";
import { suggestedCommands, type Repository, type Toolchain } from "../../api/repositories";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { TrashIcon } from "../../ui/icons";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";
import { useRemoveRepository, useUpdateRepository } from "./repositoryQueries";
import { ToolchainSelect, toolchainLabel } from "./ToolchainSelect";

interface RepositoryListProps {
  readonly repositories: readonly Repository[];
}

export function RepositoryList({ repositories }: RepositoryListProps) {
  if (repositories.length === 0) {
    return <EmptyState title="No repositories yet">Add one to start a session against it.</EmptyState>;
  }

  return (
    <section className={`${cardClasses} flex flex-col overflow-hidden`}>
      {/* Inside the card, like From GitHub beside it, so both cards start at the same height. */}
      <div className="flex items-baseline justify-between gap-3 px-4 pt-4 pb-3">
        <h2 className={sectionLabelClasses}>Added</h2>
        <span className="text-xs text-muted">
          {repositories.length} {repositories.length === 1 ? "repository" : "repositories"}
        </span>
      </div>
      <ul className="flex flex-col divide-y divide-line/70 border-t border-line/70">
        {repositories.map((repository) => (
          <RepositoryItem key={repository.id} repository={repository} />
        ))}
      </ul>
    </section>
  );
}

function RepositoryItem({ repository }: { readonly repository: Repository }) {
  const removal = useRemoveRepository();
  const [editing, setEditing] = useState(false);

  if (editing) {
    return <RepositoryEditor repository={repository} onDone={() => { setEditing(false); }} />;
  }

  return (
    <li className="flex flex-col gap-2 py-3 pr-2 pl-4">
      <div className="flex items-center justify-between gap-3">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <p className="truncate text-sm font-medium">{repository.name}</p>
            {repository.toolchain !== "None" && (
              <span className="rounded-md border border-line px-1.5 py-0.5 text-xs text-muted">
                {toolchainLabel(repository.toolchain)}
              </span>
            )}
          </div>
          <p className="mt-0.5 truncate font-mono text-xs text-muted">{repository.cloneUrl}</p>
        </div>
        <div className="flex shrink-0 items-center">
          <Button variant="quiet" size="compact" aria-label={`Edit ${repository.name}`} onClick={() => { setEditing(true); }}>
            Edit
          </Button>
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
      </div>
      <ErrorMessage error={removal.error} />
    </li>
  );
}

function RepositoryEditor({ repository, onDone }: { readonly repository: Repository; readonly onDone: () => void }) {
  const [name, setName] = useState(repository.name);
  const [toolchain, setToolchain] = useState<Toolchain>(repository.toolchain);
  const [buildCommand, setBuildCommand] = useState(repository.buildCommand ?? "");
  const [testCommand, setTestCommand] = useState(repository.testCommand ?? "");
  const update = useUpdateRepository(repository.id);
  const nameError = update.error instanceof ApiError ? update.error.validationErrors.name?.[0] : undefined;

  // Follows the toolchain until you write a command of your own.
  const chooseToolchain = (next: Toolchain) => {
    const [before, after] = [suggestedCommands[toolchain], suggestedCommands[next]];
    setBuildCommand((current) => (current === "" || current === before.buildCommand ? after.buildCommand : current));
    setTestCommand((current) => (current === "" || current === before.testCommand ? after.testCommand : current));
    setToolchain(next);
  };

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    update.mutate({ name: name.trim(), toolchain, buildCommand, testCommand }, { onSuccess: onDone });
  };

  return (
    <li className="px-4 py-3">
      <form onSubmit={submit} className="flex flex-col gap-3" noValidate>
        <p className="truncate font-mono text-xs text-muted">{repository.cloneUrl}</p>
        <div className="grid gap-3 sm:grid-cols-2">
          <label className="flex flex-col gap-1.5 text-sm">
            <span className="text-muted">Name</span>
            <input
              className={inputClasses}
              value={name}
              onChange={(event) => { setName(event.target.value); }}
              aria-invalid={nameError !== undefined}
              autoComplete="off"
            />
          </label>
          <div className="flex flex-col gap-1.5 text-sm">
            <label htmlFor={`toolchain-${repository.id}`} className="text-muted">
              Toolchain
            </label>
            <ToolchainSelect id={`toolchain-${repository.id}`} value={toolchain} onChange={chooseToolchain} />
          </div>
          <CommandField label="Build command" value={buildCommand} onChange={setBuildCommand} />
          <CommandField label="Test command" value={testCommand} onChange={setTestCommand} />
        </div>
        {nameError ? <p className="text-sm text-danger">{nameError}</p> : <ErrorMessage error={update.error} />}
        <p className="text-xs text-muted">
          Commands run in the root of the repository, such as <code className="font-mono">cd web && npm test</code>. A new toolchain applies to sessions started from now on, and to stopped sessions when they start again.
        </p>
        <div className="flex gap-2">
          <Button type="submit" variant="primary" size="compact" disabled={update.isPending || !name.trim()}>
            {update.isPending ? "Saving…" : "Save"}
          </Button>
          <Button variant="quiet" size="compact" onClick={onDone}>
            Cancel
          </Button>
        </div>
      </form>
    </li>
  );
}

interface CommandFieldProps {
  readonly label: string;
  readonly value: string;
  readonly onChange: (command: string) => void;
}

function CommandField({ label, value, onChange }: CommandFieldProps) {
  return (
    <label className="flex flex-col gap-1.5 text-sm">
      <span className="text-muted">{label}</span>
      <input
        className={`${inputClasses} font-mono`}
        value={value}
        onChange={(event) => { onChange(event.target.value); }}
        placeholder="None"
        maxLength={1000}
        autoCapitalize="none"
        autoComplete="off"
        spellCheck={false}
      />
    </label>
  );
}
