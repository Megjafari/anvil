import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  listGitHubRepositories,
  listRepositories,
  registerRepository,
  removeRepository,
  updateRepository,
  type RepositoryChanges,
} from "../../api/repositories";

export const repositoriesKey = ["repositories"] as const;
const gitHubRepositoriesKey = ["github-repositories"] as const;
const gitHubStaleTimeMs = 5 * 60_000;

export function useRepositories() {
  return useQuery({
    queryKey: repositoriesKey,
    queryFn: ({ signal }) => listRepositories(signal),
  });
}

export function useGitHubRepositories() {
  return useQuery({
    queryKey: gitHubRepositoriesKey,
    queryFn: ({ signal }) => listGitHubRepositories(signal),
    staleTime: gitHubStaleTimeMs,
  });
}

export function useRegisterRepository() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: registerRepository,
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: repositoriesKey }),
        queryClient.invalidateQueries({ queryKey: gitHubRepositoriesKey }),
      ]),
  });
}

export function useUpdateRepository(repositoryId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (changes: RepositoryChanges) => updateRepository(repositoryId, changes),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: repositoriesKey }),
  });
}

export function useRemoveRepository() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: removeRepository,
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: repositoriesKey }),
        queryClient.invalidateQueries({ queryKey: gitHubRepositoriesKey }),
      ]),
  });
}
