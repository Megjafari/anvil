import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useId, useState, type SubmitEvent } from "react";
import { ApiError } from "../../api/http";
import { fetchSessionLimits, saveSessionLimits, type SessionLimits } from "../../api/settings";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

const limitsKey = ["settings", "sessions"];
const gib = 1024 ** 3;

type Field = keyof SessionLimits;

const fields: readonly { key: Field; label: string; unit: string; hint: string }[] = [
  { key: "cpus", label: "CPU", unit: "CPUs", hint: "Cores a session may use at most" },
  { key: "memoryBytes", label: "Memory", unit: "GiB", hint: "For Claude, your tools and builds" },
  { key: "dockerMemoryBytes", label: "Docker memory", unit: "GiB", hint: "For the containers a session runs" },
  { key: "dockerStorageBytes", label: "Docker disk", unit: "GiB", hint: "Images and containers, on the server's disk" },
];

function shown(key: Field, value: number | null): string {
  if (value === null) {
    return "";
  }

  return key === "cpus" ? String(value) : String(Math.round((value / gib) * 10) / 10);
}

function parsed(key: Field, text: string): number | null {
  const value = Number(text.trim());
  return key === "cpus" ? value : Math.round(value * gib);
}

export function SessionLimitsSection() {
  const limits = useQuery({ queryKey: limitsKey, queryFn: ({ signal }) => fetchSessionLimits(signal) });

  return (
    <section aria-labelledby="session-limits" className="flex flex-col gap-3">
      <h2 id="session-limits" className={sectionLabelClasses}>
        Session limits
      </h2>
      <ErrorMessage error={limits.error} />
      {limits.data && <SessionLimitsForm saved={limits.data} />}
    </section>
  );
}

function SessionLimitsForm({ saved }: { readonly saved: SessionLimits }) {
  const id = useId();
  const [draft, setDraft] = useState<Record<Field, string>>({
    cpus: shown("cpus", saved.cpus),
    memoryBytes: shown("memoryBytes", saved.memoryBytes),
    dockerMemoryBytes: shown("dockerMemoryBytes", saved.dockerMemoryBytes),
    dockerStorageBytes: shown("dockerStorageBytes", saved.dockerStorageBytes),
  });
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: () =>
      saveSessionLimits({
        cpus: draft.cpus.trim() === "" ? null : parsed("cpus", draft.cpus),
        memoryBytes: draft.memoryBytes.trim() === "" ? null : parsed("memoryBytes", draft.memoryBytes),
        dockerMemoryBytes: draft.dockerMemoryBytes.trim() === "" ? null : parsed("dockerMemoryBytes", draft.dockerMemoryBytes),
        dockerStorageBytes: draft.dockerStorageBytes.trim() === "" ? null : parsed("dockerStorageBytes", draft.dockerStorageBytes),
      }),
    onSuccess: (limits) => { queryClient.setQueryData(limitsKey, limits); },
  });
  const errors = save.error instanceof ApiError ? Object.values(save.error.validationErrors).flat() : [];
  const allNumbers = Object.values(draft).every((value) => value.trim() === "" || (Number.isFinite(Number(value)) && Number(value) > 0));

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    save.mutate();
  };

  return (
    <form onSubmit={submit} className={`${cardClasses} flex flex-col divide-y divide-line/70 text-sm`} noValidate>
      <p className="px-4 py-3 text-xs text-muted">
        New and restarted sessions get these. Leave a field empty to keep the runner&apos;s own setting. Together they must fit on
        the server.
      </p>
      {fields.map((field) => (
        <div key={field.key} className="flex items-center justify-between gap-4 px-4 py-3">
          <label htmlFor={`${id}-${field.key}`} className="flex flex-col gap-0.5">
            <span className="font-medium">{field.label}</span>
            <span className="text-xs text-muted">{field.hint}</span>
          </label>
          <span className="flex items-center gap-2">
            <input
              id={`${id}-${field.key}`}
              inputMode="decimal"
              className={`${inputClasses} w-24 text-right font-mono`}
              value={draft[field.key]}
              placeholder="default"
              onChange={(event) => { setDraft({ ...draft, [field.key]: event.target.value }); }}
            />
            <span className="w-10 font-mono text-xs text-muted">{field.unit}</span>
          </span>
        </div>
      ))}
      <div className="flex flex-wrap items-center gap-3 px-4 py-3">
        <Button type="submit" disabled={save.isPending || !allNumbers}>
          {save.isPending ? "Saving…" : "Save"}
        </Button>
        {save.isSuccess && <span className="text-xs text-muted">Saved. Restart a session to give it the new limits.</span>}
        {!allNumbers && <span className="text-xs text-danger">Each limit is a number above 0, or empty.</span>}
      </div>
      {errors.length > 0 ? (
        <ul className="px-4 py-3 text-sm text-danger">
          {errors.map((error) => (
            <li key={error}>{error}</li>
          ))}
        </ul>
      ) : (
        <div className="px-4 empty:hidden">
          <ErrorMessage error={save.error} />
        </div>
      )}
    </form>
  );
}
