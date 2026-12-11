import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  deleteSession,
  fetchSession,
  listSessions,
  renameSession,
  restartSession,
  startSession,
  stopSession,
  type Session,
} from "../../api/sessions";
import { useLiveConnection } from "./LiveSessions";
import { sessionKey, sessionsKey } from "./sessionKeys";

const fallbackRefreshIntervalMs = 5_000;

function useRefreshInterval(): number | false {
  return useLiveConnection() ? false : fallbackRefreshIntervalMs;
}

export function useSessions() {
  return useQuery({
    queryKey: sessionsKey,
    queryFn: ({ signal }) => listSessions(signal),
    refetchInterval: useRefreshInterval(),
  });
}

export function useSession(sessionId: string) {
  return useQuery({
    queryKey: sessionKey(sessionId),
    queryFn: ({ signal }) => fetchSession(sessionId, signal),
    refetchInterval: useRefreshInterval(),
  });
}

export function useStartSession() {
  return useSessionMutation(startSession);
}

export function useRestartSession() {
  return useSessionMutation(restartSession);
}

export function useStopSession() {
  return useSessionMutation(stopSession);
}

export function useRenameSession(sessionId: string) {
  return useSessionMutation((name: string) => renameSession(sessionId, name));
}

export function useDeleteSession() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: deleteSession,
    onSuccess: async (_, sessionId) => {
      queryClient.removeQueries({ queryKey: sessionKey(sessionId) });
      await queryClient.invalidateQueries({ queryKey: sessionsKey });
    },
  });
}

function useSessionMutation<T>(change: (value: T) => Promise<Session>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: change,
    onSuccess: async (session) => {
      queryClient.setQueryData(sessionKey(session.id), session);
      await queryClient.invalidateQueries({ queryKey: sessionsKey });
    },
  });
}
