import { postJson, requestJson, requestWithoutContent } from "./http";

export type Toolchain = "None" | "DotNet" | "Node" | "Full";

export const toolchains: readonly { readonly value: Toolchain; readonly label: string }[] = [
  { value: "None", label: "None" },
  { value: "DotNet", label: ".NET" },
  { value: "Node", label: "Node.js" },
  { value: "Full", label: ".NET and Node.js" },
];

export interface Repository {
  readonly id: string;
  readonly name: string;
  readonly cloneUrl: string;
  readonly toolchain: Toolchain;
  readonly createdAt: string;
}

export interface RepositoryDefinition {
  readonly name: string;
  readonly cloneUrl: string;
  readonly toolchain?: Toolchain;
}

export interface RepositoryChanges {
  readonly name?: string;
  readonly toolchain?: Toolchain;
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

export function updateRepository(repositoryId: string, changes: RepositoryChanges): Promise<Repository> {
  return requestJson<Repository>(`${repositoriesPath}/${encodeURIComponent(repositoryId)}`, {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(changes),
  });
}

export function removeRepository(repositoryId: string): Promise<void> {
  return requestWithoutContent(`${repositoriesPath}/${encodeURIComponent(repositoryId)}`, { method: "DELETE" });
}
