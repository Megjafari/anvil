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

export interface GitHubRepository {
  readonly fullName: string;
  readonly name: string;
  readonly cloneUrl: string;
  readonly description: string | null;
  readonly isPrivate: boolean;
  readonly canPush: boolean;
  readonly pushedAt: string | null;
  readonly repositoryId: string | null;
}

export interface GitHubRepositories {
  readonly hasToken: boolean;
  readonly repositories: readonly GitHubRepository[];
}

const repositoriesPath = "/api/repositories";

export function listRepositories(signal?: AbortSignal): Promise<Repository[]> {
  return requestJson<Repository[]>(repositoriesPath, { signal });
}

export function listGitHubRepositories(signal?: AbortSignal): Promise<GitHubRepositories> {
  return requestJson<GitHubRepositories>(`${repositoriesPath}/github`, { signal });
}

export function registerRepository(definition: RepositoryDefinition): Promise<Repository> {
  return requestJson<Repository>(repositoriesPath, postJson(definition));
}

export function removeRepository(repositoryId: string): Promise<void> {
  return requestWithoutContent(`${repositoriesPath}/${encodeURIComponent(repositoryId)}`, { method: "DELETE" });
}
