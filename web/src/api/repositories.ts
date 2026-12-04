import { postJson, requestJson, requestWithoutContent } from "./http";

export interface Repository {
  readonly id: string;
  readonly name: string;
  readonly cloneUrl: string;
  readonly createdAt: string;
}

export interface RepositoryDefinition {
  readonly name: string;
  readonly cloneUrl: string;
}

const repositoriesPath = "/api/repositories";

export function listRepositories(signal?: AbortSignal): Promise<Repository[]> {
  return requestJson<Repository[]>(repositoriesPath, { signal });
}

export function registerRepository(definition: RepositoryDefinition): Promise<Repository> {
  return requestJson<Repository>(repositoriesPath, postJson(definition));
}

export function removeRepository(repositoryId: string): Promise<void> {
  return requestWithoutContent(`${repositoriesPath}/${encodeURIComponent(repositoryId)}`, { method: "DELETE" });
}
