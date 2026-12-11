import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import {
  fetchCheckpointChanges,
  listCheckpoints,
  restoreCheckpoint,
  saveCheckpoint,
  type Checkpoint,
} from "../../api/checkpoints";
import type { SessionActivity } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { formatAge } from "../../ui/formatAge";
import { Spinner } from "../../ui/Spinner";
import { cardClasses } from "../../ui/styles";

const restoreWords: Readonly<Record<string, string>> = { A: "Comes back", D: "Removed", M: "Changed back", T: "Changed back" };

interface CheckpointsViewProps {
  readonly sessionId: string;
  readonly activity: SessionActivity | null;
}

export function CheckpointsView({ sessionId, activity }: CheckpointsViewProps) {
  const queryClient = useQueryClient();
  const [chosenId, setChosenId] = useState<string | null>(null);
  const checkpoints = useQuery({ queryKey: ["checkpoints", sessionId], queryFn: ({ signal }) => listCheckpoints(sessionId, signal) });
  const { refetch } = checkpoints;
  const save = useMutation({
    mutationFn: () => saveCheckpoint(sessionId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["checkpoints", sessionId] }),
  });

  // A checkpoint is saved each time you send Claude a message, so a new turn may bring one.
  useEffect(() => {
    void refetch();
  }, [activity, refetch]);

  const chosen = checkpoints.data?.find((checkpoint) => checkpoint.id === chosenId);

  return (
    <main className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto overscroll-contain p-3">
      <div className="flex flex-wrap items-center gap-3">
        <Button disabled={save.isPending} onClick={() => { save.mutate(); }}>
          {save.isPending ? "Saving…" : "Save checkpoint"}
        </Button>
        <p className="text-sm text-muted">One is saved each time you send Claude a message.</p>
      </div>
      <ErrorMessage error={save.error ?? checkpoints.error} />
      {checkpoints.isPending && <Spinner label="Loading checkpoints" />}
      {checkpoints.data?.length === 0 && (
        <EmptyState title="No checkpoints yet">Send Claude a message, or save one now, to be able to go back to it.</EmptyState>
      )}
      {checkpoints.data && checkpoints.data.length > 0 && (
        <ul className={`${cardClasses} shrink-0 divide-y divide-line/70 overflow-hidden`}>
          {checkpoints.data.map((checkpoint) => (
            <li key={checkpoint.id}>
              <button
                type="button"
                aria-expanded={checkpoint.id === chosen?.id}
                onClick={() => { setChosenId(checkpoint.id === chosenId ? null : checkpoint.id); }}
                className="flex min-h-11 w-full items-center justify-between gap-3 px-3 py-2 text-left text-sm hover:bg-raised/60 aria-expanded:bg-raised"
              >
                <span className="min-w-0 truncate">{checkpoint.label}</span>
                <span className="shrink-0 text-xs text-muted">{formatAge(checkpoint.createdAt, new Date(checkpoints.dataUpdatedAt))}</span>
              </button>
              {checkpoint.id === chosen?.id && (
                <CheckpointDetails
                  sessionId={sessionId}
                  checkpoint={checkpoint}
                  working={activity === "Working"}
                  onRestored={() => {
                    setChosenId(null);
                    return Promise.all([
                      queryClient.invalidateQueries({ queryKey: ["checkpoints", sessionId] }),
                      queryClient.invalidateQueries({ queryKey: ["diff", sessionId] }),
                    ]);
                  }}
                />
              )}
            </li>
          ))}
        </ul>
      )}
    </main>
  );
}

interface CheckpointDetailsProps {
  readonly sessionId: string;
  readonly checkpoint: Checkpoint;
  readonly working: boolean;
  readonly onRestored: () => Promise<unknown>;
}

function CheckpointDetails({ sessionId, checkpoint, working, onRestored }: CheckpointDetailsProps) {
  const changes = useQuery({
    queryKey: ["checkpoint-changes", sessionId, checkpoint.id],
    queryFn: ({ signal }) => fetchCheckpointChanges(sessionId, checkpoint.id, signal),
    staleTime: 0,
  });
  const restore = useMutation({ mutationFn: () => restoreCheckpoint(sessionId, checkpoint.id), onSuccess: onRestored });
  const files = changes.data?.files ?? [];
  const commits = changes.data?.commitsSince ?? 0;

  return (
    <div className="flex flex-col gap-2 border-t border-line/70 bg-canvas px-3 py-3 text-sm">
      {changes.isPending && <Spinner label="Comparing with now" />}
      {changes.data && files.length === 0 && <p className="text-muted">The files are the same as at this checkpoint.</p>}
      {files.length > 0 && (
        <>
          <p>
            Restoring changes {files.length === 1 ? "1 file" : `${String(files.length)} files`}:
          </p>
          <ul className="max-h-60 overflow-y-auto font-mono text-xs">
            {files.map((file) => (
              <li key={file.path} className="flex gap-3 py-0.5">
                <span className="w-24 shrink-0 font-sans text-muted">{restoreWords[file.status] ?? file.status}</span>
                <span className="min-w-0 break-all">{file.path}</span>
              </li>
            ))}
          </ul>
          <p className="text-muted">
            {commits > 0 && `${commits === 1 ? "The commit" : `The ${String(commits)} commits`} made since stay on the branch; only the files change. `}
            What you have now is saved as a checkpoint first, so you can undo this.
          </p>
          {working ? (
            <p className="text-muted">Claude is working. Restore once it has stopped.</p>
          ) : (
            <div>
              <ConfirmButton confirmLabel="Restore files" disabled={restore.isPending} onConfirm={() => { restore.mutate(); }}>
                {restore.isPending ? "Restoring…" : "Restore"}
              </ConfirmButton>
            </div>
          )}
        </>
      )}
      <ErrorMessage error={changes.error ?? restore.error} />
    </div>
  );
}
