import type { Session } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { PlayIcon, StopIcon, TrashIcon } from "../../ui/icons";
import { describeSessionState } from "./sessionLifecycle";
import { useDeleteSession, useRestartSession, useStopSession } from "./sessionQueries";

interface SessionActionsProps {
  readonly session: Session;
  readonly label: string;
  // Starting or stopping moves the card to the other list, which remounts it: the new card takes the focus back.
  readonly focusOnMount?: boolean;
  readonly onStartOrStop?: (sessionId: string) => void;
}

export function SessionActions({ session, label, focusOnMount = false, onStartOrStop }: SessionActionsProps) {
  const restart = useRestartSession();
  const stop = useStopSession();
  const remove = useDeleteSession();
  const { canStart, canStop } = describeSessionState(session.state);
  const busy = restart.isPending || stop.isPending || remove.isPending;

  return (
    <div role="group" aria-label={label} className="flex flex-col gap-2">
      <div className="flex items-center justify-between gap-2">
        <div className="flex gap-1">
          {canStart && (
            <Button variant="quiet" size="compact" disabled={busy} autoFocus={focusOnMount} onClick={() => { onStartOrStop?.(session.id); restart.mutate(session.id); }}>
              <PlayIcon />
              {restart.isPending ? "Starting…" : "Start"}
            </Button>
          )}
          {canStop && (
            <Button variant="quiet" size="compact" disabled={busy} autoFocus={focusOnMount} onClick={() => { onStartOrStop?.(session.id); stop.mutate(session.id); }}>
              <StopIcon />
              {stop.isPending ? "Stopping…" : "Stop"}
            </Button>
          )}
        </div>
        <ConfirmButton
          quiet
          confirmLabel="Delete session"
          disabled={busy}
          onConfirm={() => {
            remove.mutate(session.id);
          }}
        >
          <TrashIcon />
          Delete
        </ConfirmButton>
      </div>
      <ErrorMessage error={restart.error ?? stop.error ?? remove.error} />
    </div>
  );
}
