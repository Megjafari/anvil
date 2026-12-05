import type { Session } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { describeSessionState } from "./sessionLifecycle";
import { useDeleteSession, useRestartSession, useStopSession } from "./sessionQueries";

interface SessionActionsProps {
  readonly session: Session;
  readonly label: string;
}

export function SessionActions({ session, label }: SessionActionsProps) {
  const restart = useRestartSession();
  const stop = useStopSession();
  const remove = useDeleteSession();
  const { canStart, canStop } = describeSessionState(session.state);
  const busy = restart.isPending || stop.isPending || remove.isPending;

  return (
    <div role="group" aria-label={label} className="flex flex-col items-end gap-2">
      <div className="flex flex-wrap justify-end gap-2">
        {canStart && (
          <Button variant="primary" disabled={busy} onClick={() => { restart.mutate(session.id); }}>
            {restart.isPending ? "Starting…" : "Start"}
          </Button>
        )}
        {canStop && (
          <Button disabled={busy} onClick={() => { stop.mutate(session.id); }}>
            {stop.isPending ? "Stopping…" : "Stop"}
          </Button>
        )}
        <ConfirmButton
          confirmLabel="Delete session"
          disabled={busy}
          onConfirm={() => {
            remove.mutate(session.id);
          }}
        >
          Delete
        </ConfirmButton>
      </div>
      <ErrorMessage error={restart.error ?? stop.error ?? remove.error} />
    </div>
  );
}
