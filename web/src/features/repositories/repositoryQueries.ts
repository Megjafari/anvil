import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { listRepositories, registerRepository, removeRepository } from "../../api/repositories";

export const repositoriesKey = ["repositories"] as const;

export function useRepositories() {
  return useQuery({
    queryKey: repositoriesKey,
    queryFn: ({ signal }) => listRepositories(signal),
  });
}

export function useRegisterRepository() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: registerRepository,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: repositoriesKey }),
  });
}

export function useRemoveRepository() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: removeRepository,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: repositoriesKey }),
  });
}
