import { useNavigate } from "react-router";
import type { Session } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { describeSessionState } from "./sessionLifecycle";
import { useDeleteSession, useRestartSession, useStopSession } from "./sessionQueries";

export function SessionActions({ session }: { readonly session: Session }) {
  const restart = useRestartSession();
  const stop = useStopSession();
  const remove = useDeleteSession();
  const navigate = useNavigate();
  const { canStart, canStop } = describeSessionState(session.state);
  const busy = restart.isPending || stop.isPending || remove.isPending;

  return (
    <div className="flex flex-col items-end gap-2">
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
            remove.mutate(session.id, {
              onSuccess: () => {
                void navigate("/");
              },
            });
          }}
        >
          Delete
        </ConfirmButton>
      </div>
      <ErrorMessage error={restart.error ?? stop.error ?? remove.error} />
    </div>
  );
}
