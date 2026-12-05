import { Link, useParams } from "react-router";
import { isSessionId, type Session } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { EmptyState } from "../../ui/EmptyState";
import { ChevronLeftIcon, PlayIcon } from "../../ui/icons";
import { cardClasses } from "../../ui/styles";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { Spinner } from "../../ui/Spinner";
import { useVisibleViewport } from "../../ui/useVisibleViewport";
import { useRepositories } from "../repositories/repositoryQueries";
import { TerminalView } from "../terminal/TerminalView";
import { describeSessionState } from "./sessionLifecycle";
import { useRestartSession, useSession } from "./sessionQueries";
import { SessionStateBadge } from "./SessionStateBadge";
import { useRepositoryNames } from "./useRepositoryNames";

export function SessionPage() {
  const { sessionId = "" } = useParams();
  const viewport = useVisibleViewport();

  return (
    <div
      style={viewport ? { height: viewport.height, transform: `translateY(${String(viewport.offsetTop)}px)` } : undefined}
      className="fixed inset-x-0 top-0 flex h-dvh flex-col pt-[env(safe-area-inset-top)] pr-[env(safe-area-inset-right)] pb-[env(safe-area-inset-bottom)] pl-[env(safe-area-inset-left)]"
    >
      {isSessionId(sessionId) ? <SessionScreen sessionId={sessionId.toLowerCase()} /> : <MissingSession />}
    </div>
  );
}

function SessionScreen({ sessionId }: { readonly sessionId: string }) {
  const session = useSession(sessionId);
  const repositoryNames = useRepositoryNames(useRepositories().data);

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

  return (
    <>
      <SessionHeader title={repositoryNames.get(session.data.repositoryId) ?? "Session"} session={session.data} />
      {session.data.state === "Running" ? (
        <TerminalView key={session.data.id} sessionId={session.data.id} />
      ) : (
        <SessionPlaceholder session={session.data} />
      )}
    </>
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
