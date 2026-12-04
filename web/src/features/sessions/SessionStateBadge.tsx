import type { Session } from "../../api/sessions";
import { describeSessionStatus, type SessionTone } from "./sessionLifecycle";

const toneClasses: Record<SessionTone, string> = {
  pending: "bg-accent/10 text-accent before:animate-pulse before:bg-accent",
  active: "bg-success/10 text-success before:bg-success",
  attention: "bg-attention/15 text-attention before:animate-pulse before:bg-attention",
  idle: "bg-raised text-muted before:bg-muted",
  failed: "bg-danger/10 text-danger before:bg-danger",
};

export function SessionStateBadge({ session }: { readonly session: Pick<Session, "state" | "activity"> }) {
  const status = describeSessionStatus(session);

  return (
    <span
      className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-medium before:size-1.5 before:rounded-full before:content-[''] ${toneClasses[status.tone]}`}
    >
      {status.label}
    </span>
  );
}
