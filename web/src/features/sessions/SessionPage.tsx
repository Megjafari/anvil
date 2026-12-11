import { Link, useParams } from "react-router";
import { isSessionId, type Session } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { EmptyState } from "../../ui/EmptyState";
import { ChevronLeftIcon, PlayIcon } from "../../ui/icons";
import { cardClasses } from "../../ui/styles";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { Spinner } from "../../ui/Spinner";
import { useMediaQuery } from "../../ui/useMediaQuery";
import { useVisibleViewport } from "../../ui/useVisibleViewport";
import { useRepositories } from "../repositories/repositoryQueries";
import { ChangesView } from "../changes/ChangesView";
import { CheckpointsView } from "../checkpoints/CheckpointsView";
import { RunsView } from "../runs/RunsView";
import { TerminalView } from "../terminal/TerminalView";
import { describeSessionState } from "./sessionLifecycle";
import { useRestartSession, useSession } from "./sessionQueries";
import { SessionStateBadge } from "./SessionStateBadge";
import { useRepositoryNames } from "./useRepositoryNames";

type SessionView = "terminal" | "changes" | "runs" | "checkpoints";
type PanelView = Exclude<SessionView, "terminal">;

export function SessionPage({ view }: { readonly view: SessionView }) {
  const { sessionId = "" } = useParams();
  const viewport = useVisibleViewport();

  return (
    <div
      style={viewport ? { height: viewport.height, transform: `translateY(${String(viewport.offsetTop)}px)` } : undefined}
      className="fixed inset-x-0 top-0 flex h-dvh flex-col pt-[env(safe-area-inset-top)] pr-[env(safe-area-inset-right)] pb-[env(safe-area-inset-bottom)] pl-[env(safe-area-inset-left)] lg:sticky lg:p-0"
    >
      {isSessionId(sessionId) ? <SessionScreen sessionId={sessionId.toLowerCase()} view={view} /> : <MissingSession />}
    </div>
  );
}

function SessionScreen({ sessionId, view }: { readonly sessionId: string; readonly view: SessionView }) {
  const session = useSession(sessionId);
  const repositories = useRepositories().data;
  const repositoryNames = useRepositoryNames(repositories);
  // Wide enough for the terminal and the changes side by side.
  const wide = useMediaQuery("(min-width: 1024px)");

  if (session.isPending) {
    return <SessionHeader title="Loading session…" />;
  }

  if (session.error) {
    return (
      <>
        <SessionHeader title="Session" />
        <div className="p-4">
          <ErrorMessage error={session.error} />
        </div>
      </>
    );
  }

  if (!session.data) {
    return <MissingSession />;
  }

  // Beside the terminal there is always a panel, the changes unless you chose another.
  const panel: PanelView = view === "terminal" ? "changes" : view;
  const panelView = {
    changes: <ChangesView key={session.data.id} sessionId={session.data.id} activity={session.data.activity} />,
    runs: (
      <RunsView
        key={session.data.id}
        sessionId={session.data.id}
        repository={repositories?.find((repository) => repository.id === session.data?.repositoryId)}
      />
    ),
    checkpoints: <CheckpointsView key={session.data.id} sessionId={session.data.id} activity={session.data.activity} />,
  }[panel];

  return (
    <>
      <SessionHeader title={repositoryNames.get(session.data.repositoryId) ?? "Session"} session={session.data} />
      {session.data.state !== "Running" ? (
        <SessionPlaceholder session={session.data} />
      ) : wide ? (
        <div className="flex min-h-0 flex-1">
          <TerminalView key={session.data.id} sessionId={session.data.id} />
          <aside aria-label="Review" className="flex min-h-0 w-[28rem] shrink-0 flex-col border-l border-line/70 xl:w-[36rem]">
            <SessionTabs sessionId={session.data.id} view={panel} views={["changes", "runs", "checkpoints"]} />
            {panelView}
          </aside>
        </div>
      ) : (
        <>
          <SessionTabs sessionId={session.data.id} view={view} views={["terminal", "changes", "runs", "checkpoints"]} />
          {view === "terminal" ? <TerminalView key={session.data.id} sessionId={session.data.id} /> : panelView}
        </>
      )}
    </>
  );
}

const viewLabels: Readonly<Record<SessionView, string>> = {
  terminal: "Terminal",
  changes: "Changes",
  runs: "Runs",
  checkpoints: "Checkpoints",
};

interface SessionTabsProps {
  readonly sessionId: string;
  readonly view: SessionView;
  readonly views: readonly SessionView[];
}

function SessionTabs({ sessionId, view, views }: SessionTabsProps) {
  return (
    <nav aria-label="Session" className="flex shrink-0 gap-1 border-b border-line/70 bg-surface/60 p-1">
      {views.map((candidate) => (
        <Link
          key={candidate}
          to={candidate === "terminal" ? `/sessions/${sessionId}` : `/sessions/${sessionId}/${candidate}`}
          replace
          aria-current={candidate === view ? "page" : undefined}
          className="flex min-h-10 flex-1 items-center justify-center rounded-lg text-sm font-medium text-muted transition-colors hover:text-ink aria-[current=page]:bg-raised aria-[current=page]:text-ink"
        >
          {viewLabels[candidate]}
        </Link>
      ))}
    </nav>
  );
}

interface SessionHeaderProps {
  readonly title: string;
  readonly session?: Session;
}

function SessionHeader({ title, session }: SessionHeaderProps) {
  return (
    <header className="flex items-center gap-2 border-b border-line/70 bg-surface/90 px-2 py-1.5 backdrop-blur-md">
      <Link
        to="/"
        aria-label="Back to sessions"
        className="inline-flex size-11 shrink-0 items-center justify-center rounded-xl text-muted transition-colors hover:bg-raised hover:text-ink active:bg-raised"
      >
        <ChevronLeftIcon />
      </Link>
      <div className="flex min-w-0 flex-1 items-center gap-2">
        <h1 className="truncate text-base font-semibold tracking-tight">{title}</h1>
        {session && <SessionStateBadge session={session} />}
        {session && (
          <span className="hidden truncate font-mono text-xs text-muted sm:inline">anvil/{session.id.replaceAll("-", "")}</span>
        )}
      </div>
    </header>
  );
}

function SessionPlaceholder({ session }: { readonly session: Session }) {
  const message = {
    Starting: "Fetching the repository and starting Claude Code…",
    Running: "",
    Stopped: "The session is stopped. Its workspace is kept, and starting it again resumes the conversation.",
    Failed: "The session failed to start.",
  }[session.state];

  return (
    <div className="flex flex-1 items-center justify-center p-4">
      <div className={`${cardClasses} flex w-full max-w-md flex-col items-center gap-4 px-6 py-8 text-center`}>
        {session.state === "Starting" && <Spinner label="Starting session" />}
        <p className="text-muted">{message}</p>
        {session.failureReason && <p className="font-mono text-xs break-all text-danger">{session.failureReason}</p>}
        {describeSessionState(session.state).canStart && <StartButton sessionId={session.id} />}
      </div>
    </div>
  );
}

function StartButton({ sessionId }: { readonly sessionId: string }) {
  const restart = useRestartSession();

  return (
    <>
      <Button variant="primary" disabled={restart.isPending} onClick={() => { restart.mutate(sessionId); }}>
        <PlayIcon />
        {restart.isPending ? "Starting…" : "Start"}
      </Button>
      <ErrorMessage error={restart.error} />
    </>
  );
}

function MissingSession() {
  return (
    <>
      <SessionHeader title="Session" />
      <div className="p-4">
        <EmptyState title="Session not found">
          <Link to="/" className="text-accent underline-offset-4 hover:underline">
            Go to sessions
          </Link>
        </EmptyState>
      </div>
    </>
  );
}
