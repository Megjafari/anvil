import { useState, type ReactNode, type SubmitEvent } from "react";
import { ApiError } from "../../api/http";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { PlusIcon } from "../../ui/icons";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";
import { suggestedCommands, type Toolchain } from "../../api/repositories";
import { useRegisterRepository } from "./repositoryQueries";
import { ToolchainSelect } from "./ToolchainSelect";

export function RepositoryForm() {
  const [name, setName] = useState("");
  const [cloneUrl, setCloneUrl] = useState("");
  const [toolchain, setToolchain] = useState<Toolchain>("None");
  const registration = useRegisterRepository();
  const fieldErrors = registration.error instanceof ApiError ? registration.error.validationErrors : {};
  const hasFieldErrors = Object.keys(fieldErrors).length > 0;

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    registration.mutate(
      { name: name.trim(), cloneUrl: cloneUrl.trim(), toolchain, ...suggestedCommands[toolchain] },
      {
        onSuccess: () => {
          setName("");
          setCloneUrl("");
          setToolchain("None");
        },
      },
    );
  };

  return (
    <form onSubmit={submit} className={`${cardClasses} flex flex-col gap-4 p-4`} noValidate>
      <h2 className={sectionLabelClasses}>Add by URL</h2>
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
      <Field label="Toolchain" error={undefined}>
        {(id) => <ToolchainSelect id={id} value={toolchain} onChange={setToolchain} />}
      </Field>
      {!hasFieldErrors && <ErrorMessage error={registration.error} />}
      <Button type="submit" variant="primary" disabled={registration.isPending} className="self-start">
        <PlusIcon />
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
