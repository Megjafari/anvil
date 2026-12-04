import { useQueryClient, type QueryClient } from "@tanstack/react-query";
import { createContext, use, useEffect, useState, type ReactNode } from "react";
import type { Repository } from "../../api/repositories";
import type { SessionEventSource } from "../../api/sessionEvents";
import type { Session } from "../../api/sessions";
import { repositoriesKey } from "../repositories/repositoryQueries";
import { sessionKey, sessionsKey } from "./sessionKeys";

const LiveConnection = createContext(false);

interface LiveSessionsProps {
  readonly source: SessionEventSource;
  readonly children: ReactNode;
}

export function LiveSessions({ source, children }: LiveSessionsProps) {
  const queryClient = useQueryClient();
  const [connected, setConnected] = useState(false);

  useEffect(
    () =>
      source.subscribe({
        sessionChanged: (session) => {
          queryClient.setQueryData(sessionKey(session.id), session);
          queryClient.setQueryData<Session[]>(sessionsKey, (sessions) => sessions && withSession(sessions, session));
          refreshUnknownRepository(queryClient, session.repositoryId);
        },
        sessionDeleted: (sessionId) => {
          queryClient.setQueryData(sessionKey(sessionId), null);
          queryClient.setQueryData<Session[]>(sessionsKey, (sessions) => sessions?.filter((session) => session.id !== sessionId));
        },
        connectionChanged: (isConnected) => {
          setConnected(isConnected);
          if (isConnected) {
            void queryClient.invalidateQueries({ queryKey: sessionsKey });
          }
        },
      }),
    [source, queryClient],
  );

  return <LiveConnection value={connected}>{children}</LiveConnection>;
}

export function useLiveConnection(): boolean {
  return use(LiveConnection);
}

function withSession(sessions: readonly Session[], session: Session): Session[] {
  return sessions.some((candidate) => candidate.id === session.id)
    ? sessions.map((candidate) => (candidate.id === session.id ? session : candidate))
    : [session, ...sessions];
}

function refreshUnknownRepository(queryClient: QueryClient, repositoryId: string): void {
  const repositories = queryClient.getQueryData<Repository[]>(repositoriesKey);
  if (repositories && !repositories.some((repository) => repository.id === repositoryId)) {
    void queryClient.invalidateQueries({ queryKey: repositoriesKey });
  }
}
