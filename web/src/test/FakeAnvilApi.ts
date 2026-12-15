import { vi } from "vitest";
import type { GitHubContributions, GitHubRepository, Repository, RepositoryChanges, RepositoryDefinition } from "../api/repositories";
import type { Checkpoint, CheckpointChanges } from "../api/checkpoints";
import type { Preview } from "../api/preview";
import type { Credentials } from "../api/credentials";
import type { NotificationSettings, SessionLimits, TelegramSettings } from "../api/settings";
import type { AgentImage, ServerUsage, SessionContainer } from "../api/server";
import type { PullRequest } from "../api/sessions";
import type { ReviewComment } from "../api/review";
import type { Run, RunKind } from "../api/runs";
import type { Session, SessionActivity, SessionState } from "../api/sessions";

interface SessionDetails {
  readonly failureReason?: string;
  readonly activity?: SessionActivity;
  readonly createdAt?: string;
  readonly name?: string;
  readonly endedAt?: string;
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
  runs: Run[] = [];
  runOutput = "";
  checkpoints: Checkpoint[] = [];
  reviewComments: ReviewComment[] = [];
  checkpointChanges: CheckpointChanges = { commitsSince: 0, files: [] };
  readonly restoredCheckpoints: string[] = [];
  pullRequest: PullRequest | null = null;
  containers: SessionContainer[] = [];
  agentImages: AgentImage[] = [];
  credentials: Credentials = { isEditable: true, hasClaudeCode: false, hasGitHub: false };
  readonly savedTokens: string[] = [];
  notifications: NotificationSettings = { needsYou: true, done: true, failed: true, delayMinutes: 5 };
  testNotifications = 0;
  sessionLimits: SessionLimits = { cpus: null, memoryBytes: null, dockerMemoryBytes: null, dockerStorageBytes: null };
  telegram: TelegramSettings = { isEditable: true, hasBotToken: false, userId: null };
  readonly savedTelegram: { botToken: string; userId: number }[] = [];
  server: ServerUsage = {
    cpuCount: 8,
    loadAverage: 2,
    memoryTotalBytes: 16e9,
    memoryAvailableBytes: 4e9,
    diskTotalBytes: 500e9,
    diskFreeBytes: 25e9,
    sessions: [],
  };
  preview: Preview = { url: "https://anvil.test:8443", sessionId: null, port: null };
  stagedPaths: string[] = [];
  commits: { hash: string; subject: string }[] = [];
  unstagedPaths: string[] = [];
  gitFailure: string | null = null;
  readonly commitMessages: string[] = [];
  readonly fileChanges: string[] = [];
  readonly gitHub: Omit<GitHubRepository, "repositoryId">[] = [];
  contributions: GitHubContributions = { hasToken: false, total: 0, days: [] };
  private nextId = 1;
  private readonly routes: readonly (readonly [string, RegExp, Handler])[] = [
    ["GET", /^\/api\/me$/, () => json({ login: this.login })],
    ["GET", /^\/api\/repositories$/, () => json(this.repositories)],
    ["GET", /^\/api\/repositories\/github$/, () => this.listGitHub()],
    ["GET", /^\/api\/repositories\/github\/contributions$/, () => json(this.contributions)],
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
    ["GET", new RegExp(`^/api/sessions/${guid}/runs$`), () => json(this.runs)],
    ["POST", new RegExp(`^/api/sessions/${guid}/runs$`), (request, match) => this.startRun(request, match[1] ?? "")],
    ["GET", new RegExp(`^/api/sessions/${guid}/runs/(\\w+)$`), (_, match) => this.readRun(match[2] ?? "")],
    ["POST", new RegExp(`^/api/sessions/${guid}/runs/(\\w+)/stop$`), (_, match) => this.stopRun(match[2] ?? "")],
    ["POST", new RegExp(`^/api/sessions/${guid}/files$`), (request) => this.changeFiles(request)],
    ["POST", new RegExp(`^/api/sessions/${guid}/commit$`), (request) => this.commit(request)],
    ["POST", new RegExp(`^/api/sessions/${guid}/push$`), (_, match) => this.push(match[1] ?? "")],
    ["GET", new RegExp(`^/api/sessions/${guid}/pull-request$`), () => json({ pullRequest: this.pullRequest })],
    ["POST", new RegExp(`^/api/sessions/${guid}/start$`), (_, match) => this.changeState(match[1], "Starting")],
    ["POST", new RegExp(`^/api/sessions/${guid}/stop$`), (_, match) => this.changeState(match[1], "Stopped")],
    ["DELETE", new RegExp(`^/api/sessions/${guid}$`), (_, match) => this.deleteSession(match[1] ?? "")],
    ["PATCH", new RegExp(`^/api/sessions/${guid}$`), (request, match) => this.renameSession(request, match[1] ?? "")],
    ["GET", new RegExp(`^/api/sessions/${guid}/checkpoints$`), () => json(this.checkpoints)],
    ["POST", new RegExp(`^/api/sessions/${guid}/checkpoints$`), () => this.saveCheckpoint("Saved by you")],
    ["GET", new RegExp(`^/api/sessions/${guid}/checkpoints/(\\d+)/changes$`), () => json(this.checkpointChanges)],
    ["POST", new RegExp(`^/api/sessions/${guid}/checkpoints/(\\d+)/restore$`), (_, match) => this.restoreCheckpoint(match[2] ?? "")],
    ["GET", new RegExp(`^/api/sessions/${guid}/review$`), () => json(this.reviewComments)],
    ["POST", new RegExp(`^/api/sessions/${guid}/review/comments$`), (request) => this.addReviewComment(request)],
    ["DELETE", new RegExp(`^/api/sessions/${guid}/review/comments/${guid}$`), (_, match) => this.removeReviewComment(match[2] ?? "")],
    ["POST", new RegExp(`^/api/sessions/${guid}/review/send$`), (request) => this.sendReview(request)],
    ["GET", /^\/api\/preview$/, () => json(this.preview)],
    ["GET", /^\/api\/server$/, () => json(this.server)],
    ["GET", /^\/api\/server\/containers$/, () => json(this.containers)],
    ["GET", /^\/api\/server\/agent-images$/, () => json(this.agentImages)],
    ["GET", /^\/api\/credentials$/, () => json(this.credentials)],
    ["GET", /^\/api\/settings\/notifications$/, () => json(this.notifications)],
    [
      "PUT",
      /^\/api\/settings\/notifications$/,
      async (request) => json((this.notifications = (await request.json()) as NotificationSettings)),
    ],
    ["GET", /^\/api\/settings\/telegram$/, () => json(this.telegram)],
    ["GET", /^\/api\/settings\/sessions$/, () => json(this.sessionLimits)],
    ["PUT", /^\/api\/settings\/sessions$/, async (request) => json((this.sessionLimits = (await request.json()) as SessionLimits))],
    [
      "PUT",
      /^\/api\/settings\/telegram$/,
      async (request) => {
        const body = (await request.json()) as { botToken: string; userId: number };
        this.savedTelegram.push(body);
        return json((this.telegram = { isEditable: true, hasBotToken: true, userId: body.userId }));
      },
    ],
    ["POST", /^\/api\/settings\/notifications\/test$/, () => ((this.testNotifications += 1), new Response(null, { status: 204 }))],
    ["PUT", /^\/api\/credentials\/(\w+)$/, (request, match) => this.setCredential(request, match[1] ?? "")],
    [
      "DELETE",
      new RegExp(`^/api/server/containers/${guid}$`),
      (_, match) => {
        this.containers = this.containers.filter((container) => container.sessionId !== match[1]);
        return new Response(null, { status: 204 });
      },
    ],
    ["GET", /^\/api\/server$/, () => json(this.server)],
    ["GET", /^\/api\/server\/containers$/, () => json(this.containers)],
    [
      "DELETE",
      new RegExp(`^/api/server/containers/${guid}$`),
      (_, match) => {
        this.containers = this.containers.filter((container) => container.sessionId !== match[1]);
        return new Response(null, { status: 204 });
      },
    ],
    ["PUT", new RegExp(`^/api/sessions/${guid}/preview$`), (request, match) => this.showPreview(request, match[1] ?? "")],
    ["DELETE", /^\/api\/preview$/, () => this.closePreview()],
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
      buildCommand: null,
      testCommand: null,
      createdAt: "2026-12-04T10:00:00Z",
    };
    this.repositories.push(repository);
    return repository;
  }

  addSession(repository: Repository, state: SessionState, details: SessionDetails = {}): Session {
    const session = {
      id: this.newId(),
      repositoryId: repository.id,
      name: details.name ?? null,
      state,
      createdAt: details.createdAt ?? "2026-12-04T11:00:00Z",
      endedAt: details.endedAt ?? null,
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

  private async setCredential(request: Request, kind: string): Promise<Response> {
    const { value } = (await request.json()) as { value: string };
    if (/\s/.test(value)) {
      return json({ title: "One or more validation errors occurred.", errors: { value: ["A token has no spaces or line breaks."] } }, 400);
    }

    this.savedTokens.push(`${kind}=${value}`);
    this.credentials = { ...this.credentials, [kind === "GitHub" ? "hasGitHub" : "hasClaudeCode"]: true };
    return new Response(null, { status: 204 });
  }

  private async registerRepository(request: Request): Promise<Response> {
    const definition = (await request.json()) as RepositoryDefinition;
    if (!definition.cloneUrl.startsWith("https://")) {
      return json({ title: "One or more validation errors occurred.", errors: { CloneUrl: ["Clone URL must be an https URL without credentials."] } }, 400);
    }

    const repository: Repository = {
      id: this.newId(),
      name: definition.name,
      cloneUrl: definition.cloneUrl,
      toolchain: definition.toolchain ?? "None",
      buildCommand: definition.buildCommand ?? null,
      testCommand: definition.testCommand ?? null,
      createdAt: "2026-12-04T12:00:00Z",
    };
    this.repositories.push(repository);
    return json(repository, 201);
  }

  private async updateRepository(request: Request, repositoryId: string): Promise<Response> {
    const changes = (await request.json()) as RepositoryChanges;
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

  private async startRun(request: Request, sessionId: string): Promise<Response> {
    const { kind } = (await request.json()) as { kind: RunKind };
    const repositoryId = this.sessions.find((session) => session.id === sessionId)?.repositoryId;
    const repository = this.repositories.find((candidate) => candidate.id === repositoryId);
    const command = kind === "Build" ? repository?.buildCommand : repository?.testCommand;
    const id = `run${String(this.runs.length + 1)}`;
    this.runs = [
      { id, name: kind, command: command ?? "", state: "Running", exitCode: null, startedAt: "2026-12-11T10:00:00Z", finishedAt: null },
      ...this.runs,
    ];
    return json({ id });
  }

  private async renameSession(request: Request, sessionId: string): Promise<Response> {
    const { name } = (await request.json()) as { name: string };
    return json(this.updateSession(sessionId, { name: name.trim() || null }));
  }

  private async addReviewComment(request: Request): Promise<Response> {
    const body = (await request.json()) as Partial<ReviewComment> & { text: string };
    const comment: ReviewComment = {
      id: `00000000-0000-0000-0000-${String(this.reviewComments.length + 1).padStart(12, "0")}`,
      path: body.path ?? null,
      line: body.line ?? null,
      isRemovedLine: body.isRemovedLine ?? false,
      code: body.code ?? null,
      text: body.text,
      createdAt: "2026-12-11T10:00:00Z",
      sentAt: null,
    };
    this.reviewComments = [...this.reviewComments, comment];
    return json(comment);
  }

  private removeReviewComment(commentId: string): Response {
    this.reviewComments = this.reviewComments.filter((comment) => comment.id !== commentId);
    return new Response(null, { status: 204 });
  }

  private async sendReview(request: Request): Promise<Response> {
    const { text } = (await request.json()) as { text: string };
    if (text.trim()) {
      await this.addReviewComment(new Request("http://test", { method: "POST", body: JSON.stringify({ text }) }));
    }

    this.reviewComments = this.reviewComments.map((comment) => ({ ...comment, sentAt: comment.sentAt ?? "2026-12-11T10:05:00Z" }));
    return json(this.reviewComments);
  }

  private saveCheckpoint(label: string): Response {
    const id = String(1765400000000 + this.checkpoints.length * 1000);
    this.checkpoints = [{ id, label, createdAt: new Date(Number(id)).toISOString() }, ...this.checkpoints];
    return json({ id });
  }

  private restoreCheckpoint(checkpointId: string): Response {
    this.restoredCheckpoints.push(checkpointId);
    this.saveCheckpoint("Before restoring");
    return new Response(null, { status: 204 });
  }

  private async showPreview(request: Request, sessionId: string): Promise<Response> {
    const { port } = (await request.json()) as { port: number };
    this.preview = { ...this.preview, sessionId, port };
    return json(this.preview);
  }

  private closePreview(): Response {
    this.preview = { ...this.preview, sessionId: null, port: null };
    return new Response(null, { status: 204 });
  }

  private readRun(runId: string): Response {
    const run = this.runs.find((candidate) => candidate.id === runId);
    return run ? json({ run, output: this.runOutput, isTruncated: false }) : new Response(null, { status: 404 });
  }

  private stopRun(runId: string): Response {
    this.runs = this.runs.map((run) => (run.id === runId ? { ...run, state: "Interrupted" } : run));
    return new Response(null, { status: 204 });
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
