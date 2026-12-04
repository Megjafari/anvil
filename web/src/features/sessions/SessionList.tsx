import { Link } from "react-router";
import type { Session } from "../../api/sessions";
import { EmptyState } from "../../ui/EmptyState";
import { formatAge } from "../../ui/formatAge";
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
      {sessions.map((session) => (
        <li key={session.id}>
          <Link
            to={`/sessions/${session.id}`}
            className="flex items-center justify-between gap-4 rounded-xl border border-line bg-surface p-4 transition-colors hover:border-muted active:bg-raised"
          >
            <div className="min-w-0">
              <p className="truncate font-medium">{repositoryNames.get(session.repositoryId) ?? "Unknown repository"}</p>
              <p className="font-mono text-xs text-muted">
                {session.id.slice(0, 8)} · started {formatAge(session.createdAt, now)}
              </p>
            </div>
            <SessionStateBadge state={session.state} />
          </Link>
        </li>
      ))}
    </ul>
  );
}
