import { useMemo } from "react";
import type { Repository } from "../../api/repositories";

export function useRepositoryNames(repositories: readonly Repository[] | undefined): ReadonlyMap<string, string> {
  return useMemo(
    () => new Map((repositories ?? []).map((repository) => [repository.id, repository.name])),
    [repositories],
  );
}
