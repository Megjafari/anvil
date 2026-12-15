import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useId, useState, type SubmitEvent } from "react";
import { fetchCredentials, setCredential, type CredentialKind } from "../../api/credentials";
import { ApiError } from "../../api/http";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses } from "../../ui/styles";

const credentialsKey = ["credentials"];

const tokens: readonly { kind: CredentialKind; label: string; hint: string }[] = [
  { kind: "ClaudeCode", label: "Claude Code token", hint: "From claude setup-token" },
  { kind: "GitHub", label: "GitHub token", hint: "Sessions push with it, and Anvil lists your repositories and pull requests" },
];

export function CredentialsSection() {
  const credentials = useQuery({ queryKey: credentialsKey, queryFn: ({ signal }) => fetchCredentials(signal) });
  const status = credentials.data;

  return (
    <section aria-labelledby="tokens" className="flex flex-col gap-3">
      <h2 id="tokens" className="font-mono text-[11px] font-medium tracking-[0.14em] text-muted uppercase">
        Tokens
      </h2>
      <ErrorMessage error={credentials.error} />
      {status && (
        <>
          <p className="text-xs text-muted">
            {status.isEditable
              ? "New sessions get a changed token. A running session keeps the old one until you restart it."
              : "This runner reads its tokens from its environment, so change them there."}
          </p>
          <ul className={`${cardClasses} divide-y divide-line/70`}>
            {tokens.map((token) => (
              <TokenRow
                key={token.kind}
                {...token}
                isSet={token.kind === "ClaudeCode" ? status.hasClaudeCode : status.hasGitHub}
                isEditable={status.isEditable}
              />
            ))}
          </ul>
        </>
      )}
    </section>
  );
}

interface TokenRowProps {
  readonly kind: CredentialKind;
  readonly label: string;
  readonly hint: string;
  readonly isSet: boolean;
  readonly isEditable: boolean;
}

function TokenRow({ kind, label, hint, isSet, isEditable }: TokenRowProps) {
  const id = useId();
  const [value, setValue] = useState("");
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: () => setCredential(kind, value.trim()),
    onSuccess: async () => {
      setValue("");
      await queryClient.invalidateQueries({ queryKey: credentialsKey });
    },
  });
  const fieldError = save.error instanceof ApiError ? save.error.validationErrors.value?.[0] : undefined;

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    save.mutate();
  };

  return (
    <li className="flex flex-col gap-2 px-4 py-3 text-sm">
      <div className="flex items-baseline justify-between gap-4">
        {isEditable ? (
          <label htmlFor={id} className="font-medium">
            {label}
          </label>
        ) : (
          <span className="font-medium">{label}</span>
        )}
        <span className={isSet ? "text-muted" : "text-attention"}>{isSet ? "Set" : "Not set"}</span>
      </div>
      <p className="text-xs text-muted">{hint}</p>
      {isEditable && (
        <form onSubmit={submit} className="flex gap-2" noValidate>
          <input
            id={id}
            type="password"
            className={`${inputClasses} min-w-0 flex-1`}
            value={value}
            onChange={(event) => { setValue(event.target.value); }}
            placeholder={isSet ? "Paste a new token to replace it" : "Paste the token"}
            autoComplete="off"
            spellCheck={false}
            aria-invalid={fieldError ? true : undefined}
          />
          <Button type="submit" disabled={save.isPending || value.trim() === ""}>
            {save.isPending ? "Saving…" : "Save"}
          </Button>
        </form>
      )}
      {fieldError ? <p className="text-sm text-danger">{fieldError}</p> : <ErrorMessage error={save.error} />}
    </li>
  );
}
