import { useState, type SubmitEvent } from "react";
import { Link, useNavigate } from "react-router";
import type { Repository } from "../../api/repositories";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { ChevronDownIcon, PlayIcon } from "../../ui/icons";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";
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
      <p className={`${cardClasses} p-4 text-sm text-muted`}>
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
    <form onSubmit={submit} className={`${cardClasses} flex flex-col gap-3 p-4`}>
      <label htmlFor="session-repository" className={sectionLabelClasses}>
        New session
      </label>
      <div className="flex flex-col gap-3 sm:flex-row">
        <div className="relative flex-1">
          <select
            id="session-repository"
            value={repositoryId}
            onChange={(event) => { setChosenId(event.target.value); }}
            className={`${inputClasses} appearance-none pr-10`}
          >
            {repositories.map((repository) => (
              <option key={repository.id} value={repository.id}>
                {repository.name}
              </option>
            ))}
          </select>
          <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-muted">
            <ChevronDownIcon />
          </span>
        </div>
        <Button type="submit" variant="primary" disabled={start.isPending}>
          <PlayIcon />
          {start.isPending ? "Starting…" : "Start session"}
        </Button>
      </div>
      <ErrorMessage error={start.error} />
    </form>
  );
}
