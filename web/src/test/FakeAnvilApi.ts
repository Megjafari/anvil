import { vi } from "vitest";
import type { GitHubRepository, Repository, Toolchain } from "../api/repositories";
import type { Session, SessionActivity, SessionState } from "../api/sessions";

interface SessionDetails {
  readonly failureReason?: string;
  readonly activity?: SessionActivity;
  readonly createdAt?: string;
}

type Handler = (request: Request, match: RegExpMatchArray) => Response | Promise<Response>;

const guid = "([0-9a-f-]{36})";

export class FakeAnvilApi {
  readonly repositories: Repository[] = [];
  readonly sessions: Session[] = [];
  readonly requests: string[] = [];
  login: string | null = null;
  gitHubToken = false;
  gitHubFailure: string | null = null;
  patch = "";
  patchIsTruncated = false;
  stagedPaths: string[] = [];
  commits: { hash: string; subject: string }[] = [];
  unstagedPaths: string[] = [];
  gitFailure: string | null = null;
  readonly commitMessages: string[] = [];
  readonly fileChanges: string[] = [];
  readonly gitHub: Omit<GitHubRepository, "repositoryId">[] = [];
  private nextId = 1;
  private readonly routes: readonly (readonly [string, RegExp, Handler])[] = [
    ["GET", /^\/api\/me$/, () => json({ login: this.login })],
    ["GET", /^\/api\/repositories$/, () => json(this.repositories)],
    ["GET", /^\/api\/repositories\/github$/, () => this.listGitHub()],
    ["POST", /^\/api\/repositories$/, (request) => this.registerRepository(request)],
    ["PATCH", new RegExp(`^/api/repositories/${guid}$`), (request, match) => this.updateRepository(request, match[1] ?? "")],
    ["DELETE", new RegExp(`^/api/repositories/${guid}$`), (_, match) => this.removeRepository(match[1] ?? "")],
    ["GET", /^\/api\/sessions$/, () => json(this.sessions)],
    ["POST", /^\/api\/sessions$/, (request) => this.startSession(request)],
    ["GET", new RegExp(`^/api/sessions/${guid}$`), (_, match) => this.withSession(match[1], (session) => json(session))],
    [
      "GET",
      new RegExp(`^/api/sessions/${guid}/diff$`),
      () => json({ patch: this.patch, isTruncated: this.patchIsTruncated, stagedPaths: this.stagedPaths, unstagedPaths: this.unstagedPaths, commits: this.commits }),
    ],
    ["POST", new RegExp(`^/api/sessions/${guid}/files$`), (request) => this.changeFiles(request)],
    ["POST", new RegExp(`^/api/sessions/${guid}/commit$`), (request) => this.commit(request)],
    ["POST", new RegExp(`^/api/sessions/${guid}/push$`), (_, match) => this.push(match[1] ?? "")],
    ["POST", new RegExp(`^/api/sessions/${guid}/start$`), (_, match) => this.changeState(match[1], "Starting")],
    ["POST", new RegExp(`^/api/sessions/${guid}/stop$`), (_, match) => this.changeState(match[1], "Stopped")],
    ["DELETE", new RegExp(`^/api/sessions/${guid}$`), (_, match) => this.deleteSession(match[1] ?? "")],
  ];

  install(): this {
    vi.stubGlobal("fetch", (input: RequestInfo | URL, init?: RequestInit) =>
      this.handle(new Request(new URL(input instanceof Request ? input.url : input, "http://anvil.test"), init)),
    );
    return this;
  }

  addRepository(name: string): Repository {
    const repository: Repository = {
      id: this.newId(),
      name,
      cloneUrl: `https://github.com/example/${name}.git`,
      toolchain: "None",
      createdAt: "2026-12-04T10:00:00Z",
    };
    this.repositories.push(repository);
    return repository;
  }

  addSession(repository: Repository, state: SessionState, details: SessionDetails = {}): Session {
    const session = {
      id: this.newId(),
      repositoryId: repository.id,
      state,
      createdAt: details.createdAt ?? "2026-12-04T11:00:00Z",
      endedAt: null,
      failureReason: details.failureReason ?? null,
      activity: details.activity ?? null,
      activityChangedAt: details.activity ? "2026-12-04T11:30:00Z" : null,
    };
    this.sessions.push(session);
    return session;
  }

  updateSession(sessionId: string, changes: Partial<Omit<Session, "id">>): Session {
    const index = this.sessions.findIndex((session) => session.id === sessionId);
    const current = this.sessions[index];
    if (!current) {
      throw new Error(`No session ${sessionId}.`);
    }

    const changed = { ...current, ...changes };
    this.sessions.splice(index, 1, changed);
    return changed;
  }

  addGitHubRepository(fullName: string, details: { readonly isPrivate?: boolean; readonly canPush?: boolean } = {}): void {
    this.gitHubToken = true;
    this.gitHub.push({
      fullName,
      name: fullName.split("/")[1] ?? fullName,
      cloneUrl: `https://github.com/${fullName}.git`,
      description: null,
      isPrivate: details.isPrivate ?? false,
      canPush: details.canPush ?? true,
      pushedAt: "2026-12-04T10:00:00Z",
    });
  }

  private listGitHub(): Response {
    if (this.gitHubFailure) {
      return json({ title: "Bad Gateway", detail: this.gitHubFailure }, 502);
    }

    return json({
      hasToken: this.gitHubToken,
      repositories: this.gitHub.map((repository) => ({
        ...repository,
        repositoryId: this.repositories.find((registered) => registered.cloneUrl === repository.cloneUrl)?.id ?? null,
      })),
    });
  }

  private async handle(request: Request): Promise<Response> {
    const path = new URL(request.url).pathname;
    this.requests.push(`${request.method} ${path}`);

    for (const [method, pattern, handler] of this.routes) {
      const match = path.match(pattern);
      if (request.method === method && match) {
        return handler(request, match);
      }
    }

    return new Response(null, { status: 404 });
  }

  private async registerRepository(request: Request): Promise<Response> {
    const definition = (await request.json()) as { name: string; cloneUrl: string; toolchain?: Toolchain };
    if (!definition.cloneUrl.startsWith("https://")) {
      return json({ title: "One or more validation errors occurred.", errors: { CloneUrl: ["Clone URL must be an https URL without credentials."] } }, 400);
    }

    const repository: Repository = { id: this.newId(), ...definition, toolchain: definition.toolchain ?? "None", createdAt: "2026-12-04T12:00:00Z" };
    this.repositories.push(repository);
    return json(repository, 201);
  }

  private async updateRepository(request: Request, repositoryId: string): Promise<Response> {
    const changes = (await request.json()) as { name?: string; toolchain?: Toolchain };
    const index = this.repositories.findIndex((repository) => repository.id === repositoryId);
    const current = this.repositories[index];
    if (!current) {
      return new Response(null, { status: 404 });
    }

    if (this.repositories.some((other) => other.id !== repositoryId && other.name === changes.name)) {
      return json({ title: "One or more validation errors occurred.", errors: { Name: ["A repository with this name already exists."] } }, 400);
    }

    const updated = { ...current, ...changes };
    this.repositories.splice(index, 1, updated);
    return json(updated);
  }

  private removeRepository(repositoryId: string): Response {
    if (this.sessions.some((session) => session.repositoryId === repositoryId)) {
      return json("Delete the repository's sessions first.", 409);
    }

    this.repositories.splice(this.repositories.findIndex((repository) => repository.id === repositoryId), 1);
    return new Response(null, { status: 204 });
  }

  private async startSession(request: Request): Promise<Response> {
    const { repositoryId } = (await request.json()) as { repositoryId: string };
    const repository = this.repositories.find((candidate) => candidate.id === repositoryId);
    if (!repository) {
      return json({ errors: { RepositoryId: ["No repository with this id exists."] } }, 400);
    }

    return json(this.addSession(repository, "Starting"), 201);
  }

  private async changeFiles(request: Request): Promise<Response> {
    const { action, paths } = (await request.json()) as { action: string; paths: string[] };
    this.fileChanges.push(`${action} ${paths.join(", ")}`);
    const others = (list: string[]) => list.filter((path) => !paths.includes(path));
    this.stagedPaths = action === "Stage" ? [...others(this.stagedPaths), ...paths] : others(this.stagedPaths);
    this.unstagedPaths = action === "Unstage" ? [...others(this.unstagedPaths), ...paths] : others(this.unstagedPaths);
    return new Response(null, { status: 204 });
  }

  private async commit(request: Request): Promise<Response> {
    const { message } = (await request.json()) as { message: string };
    this.commitMessages.push(message);
    if (this.gitFailure) {
      return json({ title: "The changes could not be committed.", detail: this.gitFailure }, 422);
    }

    this.stagedPaths = [];
    return new Response(null, { status: 204 });
  }

  private push(sessionId: string): Response {
    if (this.gitFailure) {
      return json({ title: "The branch could not be pushed.", detail: this.gitFailure }, 422);
    }

    const branch = `anvil/${sessionId.replaceAll("-", "")}`;
    return json({ branch, pullRequestUrl: `https://github.com/example/anvil/compare/${branch}?expand=1` });
  }

  private changeState(sessionId: string | undefined, state: SessionState): Response {
    return this.withSession(sessionId, (session) => {
      const changed = { ...session, state, failureReason: null, activity: null, activityChangedAt: null };
      this.sessions.splice(this.sessions.indexOf(session), 1, changed);
      return json(changed);
    });
  }

  private deleteSession(sessionId: string): Response {
    return this.withSession(sessionId, (session) => {
      this.sessions.splice(this.sessions.indexOf(session), 1);
      return new Response(null, { status: 204 });
    });
  }

  private withSession(sessionId: string | undefined, respond: (session: Session) => Response): Response {
    const session = this.sessions.find((candidate) => candidate.id === sessionId);
    return session ? respond(session) : new Response(null, { status: 404 });
  }

  private newId(): string {
    const id = String(this.nextId++).padStart(12, "0");
    return `00000000-0000-7000-8000-${id}`;
  }
}

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}
