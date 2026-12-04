import { useState, type ReactNode, type SubmitEvent } from "react";
import { ApiError } from "../../api/http";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { useRegisterRepository } from "./repositoryQueries";

const inputClasses =
  "min-h-11 w-full rounded-lg border border-line bg-canvas px-3 text-base text-ink placeholder:text-muted/60 focus:border-accent focus:outline-none sm:text-sm";

export function RepositoryForm() {
  const [name, setName] = useState("");
  const [cloneUrl, setCloneUrl] = useState("");
  const registration = useRegisterRepository();
  const fieldErrors = registration.error instanceof ApiError ? registration.error.validationErrors : {};
  const hasFieldErrors = Object.keys(fieldErrors).length > 0;

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    registration.mutate(
      { name: name.trim(), cloneUrl: cloneUrl.trim() },
      {
        onSuccess: () => {
          setName("");
          setCloneUrl("");
        },
      },
    );
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-4 rounded-xl border border-line bg-surface p-4" noValidate>
      <h2 className="font-medium">Add repository</h2>
      <Field label="Name" error={fieldErrors.name?.[0]}>
        {(id, describedBy) => (
          <input
            id={id}
            aria-describedby={describedBy}
            className={inputClasses}
            value={name}
            onChange={(event) => { setName(event.target.value); }}
            placeholder="anvil"
            autoComplete="off"
            required
          />
        )}
      </Field>
      <Field label="Clone URL" error={fieldErrors.cloneUrl?.[0]}>
        {(id, describedBy) => (
          <input
            id={id}
            aria-describedby={describedBy}
            className={inputClasses}
            value={cloneUrl}
            onChange={(event) => { setCloneUrl(event.target.value); }}
            placeholder="https://github.com/owner/repository.git"
            type="url"
            inputMode="url"
            autoCapitalize="none"
            autoComplete="off"
            spellCheck={false}
            required
          />
        )}
      </Field>
      {!hasFieldErrors && <ErrorMessage error={registration.error} />}
      <Button type="submit" variant="primary" disabled={registration.isPending} className="self-start">
        {registration.isPending ? "Adding…" : "Add repository"}
      </Button>
    </form>
  );
}

interface FieldProps {
  readonly label: string;
  readonly error: string | undefined;
  readonly children: (id: string, describedBy: string | undefined) => ReactNode;
}

function Field({ label, error, children }: FieldProps) {
  const id = `repository-${label.toLowerCase().replaceAll(" ", "-")}`;
  const errorId = `${id}-error`;

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm text-muted">
        {label}
      </label>
      {children(id, error ? errorId : undefined)}
      {error && (
        <p id={errorId} className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
