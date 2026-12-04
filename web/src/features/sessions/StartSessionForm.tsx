import { useState, type SubmitEvent } from "react";
import { Link, useNavigate } from "react-router";
import type { Repository } from "../../api/repositories";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { useStartSession } from "./sessionQueries";

interface StartSessionFormProps {
  readonly repositories: readonly Repository[];
}

export function StartSessionForm({ repositories }: StartSessionFormProps) {
  const [chosenId, setChosenId] = useState<string | null>(null);
  const start = useStartSession();
  const navigate = useNavigate();
  const repositoryId = chosenId ?? repositories[0]?.id;

  if (!repositoryId) {
    return (
      <p className="rounded-xl border border-line bg-surface p-4 text-sm text-muted">
        <Link to="/repositories" className="text-accent underline-offset-4 hover:underline">
          Add a repository
        </Link>{" "}
        to start a session.
      </p>
    );
  }

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    start.mutate(repositoryId, {
      onSuccess: (session) => {
        void navigate(`/sessions/${session.id}`);
      },
    });
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-3 rounded-xl border border-line bg-surface p-4">
      <label htmlFor="session-repository" className="text-sm text-muted">
        New session
      </label>
      <div className="flex flex-col gap-3 sm:flex-row">
        <select
          id="session-repository"
          value={repositoryId}
          onChange={(event) => { setChosenId(event.target.value); }}
          className="min-h-11 flex-1 rounded-lg border border-line bg-canvas px-3 text-base text-ink focus:border-accent focus:outline-none sm:text-sm"
        >
          {repositories.map((repository) => (
            <option key={repository.id} value={repository.id}>
              {repository.name}
            </option>
          ))}
        </select>
        <Button type="submit" variant="primary" disabled={start.isPending}>
          {start.isPending ? "Starting…" : "Start session"}
        </Button>
      </div>
      <ErrorMessage error={start.error} />
    </form>
  );
}
