import { Link } from "react-router";
import { shortSessionId, type Session } from "../../api/sessions";
import { EmptyState } from "../../ui/EmptyState";
import { formatAge } from "../../ui/formatAge";
import { SessionActions } from "./SessionActions";
import { needsAttention } from "./sessionLifecycle";
import { SessionStateBadge } from "./SessionStateBadge";

interface SessionListProps {
  readonly sessions: readonly Session[];
  readonly repositoryNames: ReadonlyMap<string, string>;
  readonly now: Date;
}

export function SessionList({ sessions, repositoryNames, now }: SessionListProps) {
  if (sessions.length === 0) {
    return <EmptyState title="No sessions yet">Start one above and it shows up here.</EmptyState>;
  }

  return (
    <ul className="flex flex-col gap-3">
      {sessions.map((session) => {
        const name = repositoryNames.get(session.repositoryId) ?? "Unknown repository";
        return (
          <li
            key={session.id}
            className={`overflow-hidden rounded-xl border bg-surface ${needsAttention(session) ? "border-attention/50" : "border-line"}`}
          >
            <Link
              to={`/sessions/${session.id}`}
              className="flex items-center justify-between gap-4 p-4 transition-colors hover:bg-raised/40 active:bg-raised"
            >
              <div className="min-w-0">
                <p className="truncate font-medium">{name}</p>
                <p className="font-mono text-xs text-muted">
                  {shortSessionId(session.id)} · started {formatAge(session.createdAt, now)}
                </p>
              </div>
              <SessionStateBadge session={session} />
            </Link>
            <div className="border-t border-line px-4 py-2">
              <SessionActions session={session} label={`${name} ${shortSessionId(session.id)}`} />
            </div>
          </li>
        );
      })}
    </ul>
  );
}
