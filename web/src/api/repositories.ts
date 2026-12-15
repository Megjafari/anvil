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
  readonly buildCommand: string | null;
  readonly testCommand: string | null;
  readonly createdAt: string;
}

export interface RepositoryDefinition {
  readonly name: string;
  readonly cloneUrl: string;
  readonly toolchain?: Toolchain;
  readonly buildCommand?: string;
  readonly testCommand?: string;
}

// A field left out keeps its value; an empty command removes it.
export interface RepositoryChanges {
  readonly name?: string;
  readonly toolchain?: Toolchain;
  readonly buildCommand?: string;
  readonly testCommand?: string;
}

// What a repository with the toolchain most likely builds and tests with.
export const suggestedCommands: Readonly<Record<Toolchain, { readonly buildCommand: string; readonly testCommand: string }>> = {
  None: { buildCommand: "", testCommand: "" },
  DotNet: { buildCommand: "dotnet build", testCommand: "dotnet test" },
  Node: { buildCommand: "npm run build", testCommand: "npm test" },
  Full: { buildCommand: "", testCommand: "" },
};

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

export interface ContributionDay {
  readonly date: string;
  readonly count: number;
  // GitHub's own level for the day, 0 to 4.
  readonly level: number;
}

export interface GitHubContributions {
  readonly hasToken: boolean;
  readonly total: number;
  readonly days: readonly ContributionDay[];
}

export function fetchGitHubContributions(signal?: AbortSignal): Promise<GitHubContributions> {
  return requestJson<GitHubContributions>(`${repositoriesPath}/github/contributions`, { signal });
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
