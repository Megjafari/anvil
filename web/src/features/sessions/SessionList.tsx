import { Link } from "react-router";
import { sessionBranch, shortSessionId, type Session } from "../../api/sessions";
import { EmptyState } from "../../ui/EmptyState";
import { formatAge } from "../../ui/formatAge";
import { ChevronRightIcon } from "../../ui/icons";
import { cardClasses } from "../../ui/styles";
import { SessionActions } from "./SessionActions";
import { needsAttention } from "./sessionLifecycle";
import { SessionStateBadge } from "./SessionStateBadge";

interface SessionListProps {
  readonly sessions: readonly Session[];
  readonly repositoryNames: ReadonlyMap<string, string>;
  readonly now: Date;
  readonly focusedSessionId?: string | null;
  readonly onStartOrStop?: (sessionId: string) => void;
}

export function SessionList({ sessions, repositoryNames, now, focusedSessionId, onStartOrStop }: SessionListProps) {
  if (sessions.length === 0) {
    return <EmptyState title="No sessions yet">Start one above and it shows up here.</EmptyState>;
  }

  return (
    <ul className="grid gap-3 md:grid-cols-2 2xl:grid-cols-3">
      {sessions.map((session) => {
        const repositoryName = repositoryNames.get(session.repositoryId) ?? "Unknown repository";
        const name = session.name ?? repositoryName;
        return (
          <li
            key={session.id}
            className={`${cardClasses} overflow-hidden transition-colors ${needsAttention(session) ? "border-attention/40" : "hover:border-muted/60"}`}
          >
            <Link
              to={`/sessions/${session.id}`}
              className="group flex items-center gap-3 px-4 pt-4 pb-3 transition-colors active:bg-raised/60"
            >
              <div className="flex min-w-0 flex-1 flex-col gap-1.5">
                <div className="flex items-center justify-between gap-3">
                  <p className="truncate text-base font-semibold tracking-tight">{name}</p>
                  <SessionStateBadge session={session} />
                </div>
                <p className="truncate text-xs text-muted">
                  {session.name && (
                    <>
                      {repositoryName}
                      <span aria-hidden="true"> · </span>
                    </>
                  )}
                  {session.endedAt ? `ended ${formatAge(session.endedAt, now)}` : `started ${formatAge(session.createdAt, now)}`}
                </p>
                <p className="truncate font-mono text-xs text-muted">{sessionBranch(session.id)}</p>
              </div>
              <span className="text-muted transition-transform group-hover:translate-x-0.5">
                <ChevronRightIcon />
              </span>
            </Link>
            <div className="border-t border-line/70 px-2 py-1">
              <SessionActions
                session={session}
                label={`${name} ${shortSessionId(session.id)}`}
                focusOnMount={session.id === focusedSessionId}
                onStartOrStop={onStartOrStop}
              />
            </div>
          </li>
        );
      })}
    </ul>
  );
}
