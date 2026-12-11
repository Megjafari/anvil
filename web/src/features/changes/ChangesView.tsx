import { useMutation, useQuery } from "@tanstack/react-query";
import { useEffect, useMemo, useState } from "react";
import { changeFiles, fetchSessionDiff, type FileAction, type SessionActivity } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ConfirmButton } from "../../ui/ConfirmButton";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { ChevronRightIcon } from "../../ui/icons";
import { Spinner } from "../../ui/Spinner";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";
import { CommitPanel } from "./CommitPanel";
import { highlightLine, languageOf } from "./highlight";
import { CommentForm } from "../review/CommentForm";
import { ReviewPanel } from "../review/ReviewPanel";
import { numberLines, parseDiff, type FileDiff, type LineNumber } from "./parseDiff";

const workingRefreshIntervalMs = 5_000;

interface ChangesViewProps {
  readonly sessionId: string;
  readonly activity: SessionActivity | null;
}

export function ChangesView({ sessionId, activity }: ChangesViewProps) {
  const diff = useQuery({
    queryKey: ["diff", sessionId],
    queryFn: ({ signal }) => fetchSessionDiff(sessionId, signal),
    select: ({ patch, isTruncated, stagedPaths, unstagedPaths, commits }) => ({
      files: parseDiff(patch),
      isTruncated,
      commits,
      staged: new Set(stagedPaths),
      unstaged: new Set(unstagedPaths),
      unstagedPaths,
    }),
    // shortcut: sends the whole patch on every poll, add an ETag on the runner's diff when patches get large.
    refetchInterval: activity === "Working" ? workingRefreshIntervalMs : false,
  });

  // Claude's last edits land just before it stops working, after the last poll.
  const { refetch } = diff;
  useEffect(() => {
    void refetch({ cancelRefetch: false });
  }, [activity, refetch]);

  return (
    <main className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto overscroll-contain p-3">
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm text-muted">
          {diff.data && summarize(diff.data.files)}
          {diff.dataUpdatedAt > 0 && <span className="block text-xs">Updated {new Date(diff.dataUpdatedAt).toLocaleTimeString()}</span>}
        </p>
        <Button variant="quiet" size="compact" disabled={diff.isFetching} onClick={() => { void diff.refetch(); }}>
          {diff.isFetching ? "Refreshing…" : "Refresh"}
        </Button>
      </div>
      <ErrorMessage error={diff.error} />
      {diff.isPending && <Spinner label="Loading changes" />}
      {diff.data?.isTruncated && (
        <p role="status" className="rounded-lg bg-attention/10 px-3 py-2 text-sm text-attention">
          There are too many changes to show them all. The last file may be cut off, and others may be missing.
        </p>
      )}
      {diff.data?.files.length === 0 && (
        <EmptyState title="No changes yet">What Claude changes in the repository shows up here.</EmptyState>
      )}
      <ul className="flex flex-col gap-2">
        {diff.data?.files.map((file) => (
          <li key={file.path} className={`${cardClasses} shrink-0 overflow-hidden`}>
            <FileChanges
              file={file}
              stage={stageOf(file.path, diff.data)}
              sessionId={sessionId}
              onChanged={() => { void diff.refetch(); }}
            />
          </li>
        ))}
      </ul>
      <ReviewPanel sessionId={sessionId} />
      {diff.data && diff.data.files.length > 0 && (
        <CommitPanel
          sessionId={sessionId}
          stagedCount={diff.data.staged.size}
          unstagedPaths={diff.data.unstagedPaths}
          onChanged={() => { void diff.refetch(); }}
        />
      )}
      {diff.data && diff.data.commits.length > 0 && (
        <section aria-labelledby="session-commits" className={`${cardClasses} shrink-0 p-3`}>
          <h2 id="session-commits" className={sectionLabelClasses}>
            Commits on this branch
          </h2>
          <ol className="mt-2 flex flex-col gap-1.5">
            {diff.data.commits.map((commit) => (
              <li key={commit.hash} className="flex gap-3 text-sm">
                <span className="shrink-0 font-mono text-xs leading-5 text-muted">{commit.hash}</span>
                <span className="min-w-0 break-words">{commit.subject}</span>
              </li>
            ))}
          </ol>
        </section>
      )}
    </main>
  );
}

const shownLineLimit = 1_000;

type FileStage = "Staged" | "Partly staged" | "Not staged" | "Committed";

function stageOf(path: string, lists: { readonly staged: ReadonlySet<string>; readonly unstaged: ReadonlySet<string> }): FileStage {
  const staged = lists.staged.has(path);
  const unstaged = lists.unstaged.has(path);
  return staged && unstaged ? "Partly staged" : staged ? "Staged" : unstaged ? "Not staged" : "Committed";
}

interface FileChangesProps {
  readonly file: FileDiff;
  readonly stage: FileStage;
  readonly sessionId: string;
  readonly onChanged: () => void;
}

function FileChanges({ file, stage, sessionId, onChanged }: FileChangesProps) {
  const [open, setOpen] = useState(false);
  const change = useMutation({ mutationFn: (action: FileAction) => changeFiles(sessionId, action, [file.path]), onSuccess: onChanged });
  const [showAll, setShowAll] = useState(false);
  const isBinary = file.lines.some((line) => line.startsWith("Binary files "));
  const shown = showAll ? file.lines : file.lines.slice(0, shownLineLimit);
  const hidden = file.lines.length - shown.length;
  const language = languageOf(file.path);
  const numbers = useMemo(() => numberLines(file.lines), [file.lines]);
  // The line being commented on, by its index in the diff, or the whole file.
  const [commentAt, setCommentAt] = useState<number | "file" | null>(null);
  const closeComment = () => { setCommentAt(null); };

  return (
    <details className="group" onToggle={(event) => { setOpen(event.currentTarget.open); }}>
      <summary className="flex min-h-11 cursor-pointer flex-wrap items-center gap-x-3 gap-y-1 px-3 py-2 select-none">
        <span className="text-muted transition-transform group-open:rotate-90">
          <ChevronRightIcon />
        </span>
        <span className="min-w-48 flex-1 font-mono text-xs break-all">{file.path}</span>
        {/* Below the path on a narrow screen, so the path is not squeezed. */}
        <span className="ml-auto flex shrink-0 items-center gap-2 text-xs">
          <span className={stage === "Staged" ? "text-accent" : "text-muted"}>{stage}</span>
          {file.status !== "Modified" && <span className="text-muted">{file.status}</span>}
          {isBinary ? (
            <span className="text-muted">Binary</span>
          ) : (
            <>
              <span className="text-success">+{file.added}</span>
              <span className="text-danger">−{file.removed}</span>
            </>
          )}
          {stage !== "Committed" && (
            <Button
              variant="quiet"
              size="compact"
              disabled={change.isPending}
              aria-label={`${stage === "Staged" ? "Unstage" : "Stage"} ${file.path}`}
              onClick={(event) => {
                // Inside the summary, so the click must not also open or close the file.
                event.preventDefault();
                change.mutate(stage === "Staged" ? "Unstage" : "Stage");
              }}
            >
              {stage === "Staged" ? "Unstage" : "Stage"}
            </Button>
          )}
        </span>
      </summary>
      {change.error && (
        <div className="px-3 pb-2">
          <ErrorMessage error={change.error} />
        </div>
      )}
      {open && (
        <div className="flex items-center justify-between gap-2 border-t border-line/70 px-3 py-2">
          <Button variant="quiet" size="compact" onClick={() => { setCommentAt(commentAt === "file" ? null : "file"); }}>
            Comment on file
          </Button>
          {stage !== "Committed" && (
            <ConfirmButton quiet confirmLabel={`Discard ${file.path}`} disabled={change.isPending} onConfirm={() => { change.mutate("Discard"); }}>
              Discard changes
            </ConfirmButton>
          )}
        </div>
      )}
      {open && commentAt === "file" && (
        <CommentForm sessionId={sessionId} target={{ path: file.path }} label={`Comment on ${file.path}`} onDone={closeComment} />
      )}
      {open && isBinary && <p className="border-t border-line/70 px-3 py-2 text-xs text-muted">Binary file, not shown.</p>}
      {open && !isBinary && (
        <div className="border-t border-line/70">
          {/* The comment form goes between two parts of the diff, since a form can not sit inside code. */}
          {splitAt(shown, typeof commentAt === "number" ? commentAt : null).map(({ start, lines }) => (
            <div key={start}>
              <pre className="overflow-x-auto py-2 font-mono text-xs leading-5">
                <code className="block w-max min-w-full">
                  {lines.map((line, offset) => (
                    <DiffLine
                      key={start + offset}
                      line={line}
                      language={language}
                      number={numbers[start + offset] ?? null}
                      onComment={() => { setCommentAt(start + offset); }}
                    />
                  ))}
                </code>
              </pre>
              {commentAt === start + lines.length - 1 && numbers[commentAt] && (
                <CommentForm
                  sessionId={sessionId}
                  target={{ path: file.path, line: numbers[commentAt].line, isRemovedLine: numbers[commentAt].isRemoved, code: line(shown, commentAt) }}
                  label={`Comment on ${numbers[commentAt].isRemoved ? "removed line" : "line"} ${String(numbers[commentAt].line)}`}
                  onDone={closeComment}
                />
              )}
            </div>
          ))}
          {hidden > 0 && (
            <div className="border-t border-line/70 px-3 py-2">
              <Button variant="quiet" size="compact" onClick={() => { setShowAll(true); }}>
                Show {hidden} more {hidden === 1 ? "line" : "lines"}
              </Button>
            </div>
          )}
        </div>
      )}
    </details>
  );
}

// Splits the lines after the one at the index, or not at all.
function splitAt(lines: readonly string[], index: number | null): { start: number; lines: readonly string[] }[] {
  return index === null || index >= lines.length - 1
    ? [{ start: 0, lines }]
    : [
        { start: 0, lines: lines.slice(0, index + 1) },
        { start: index + 1, lines: lines.slice(index + 1) },
      ];
}

function line(lines: readonly string[], index: number): string {
  return (lines[index] ?? "").slice(1);
}

interface DiffLineProps {
  readonly line: string;
  readonly language: ReturnType<typeof languageOf>;
  readonly number: LineNumber | null;
  readonly onComment: () => void;
}

function DiffLine({ line, language, number, onComment }: DiffLineProps) {
  const sign = line.charAt(0);
  const content =
    !language || !["+", "-", " "].includes(sign) ? (
      <span className={`block px-3 ${lineClasses(line)}`}>{line || " "}</span>
    ) : (
      // shortcut: highlights each line on its own, so a comment or string spanning lines loses its colour; highlight whole hunks if that bothers.
      <span className={`block px-3 ${lineBackground(sign)}`}>
        <span className={signClasses(sign)}>{sign}</span>
        <span dangerouslySetInnerHTML={{ __html: highlightLine(line.slice(1), language) }} />
      </span>
    );

  return number ? (
    <button
      type="button"
      title={`Comment on ${number.isRemoved ? "removed line" : "line"} ${String(number.line)}`}
      onClick={onComment}
      className="block w-full cursor-pointer text-left hover:brightness-125 focus-visible:outline focus-visible:outline-accent"
    >
      {content}
    </button>
  ) : (
    content
  );
}

function lineClasses(line: string): string {
  switch (line.charAt(0)) {
    case "+":
      return "bg-success/10 text-success";
    case "-":
      return "bg-danger/10 text-danger";
    case " ":
      return "";
    default:
      return "text-muted";
  }
}

function lineBackground(sign: string): string {
  return sign === "+" ? "bg-success/10" : sign === "-" ? "bg-danger/10" : "";
}

function signClasses(sign: string): string {
  return sign === "+" ? "text-success" : sign === "-" ? "text-danger" : "";
}

function summarize(files: readonly FileDiff[]): string {
  const added = files.reduce((sum, file) => sum + file.added, 0);
  const removed = files.reduce((sum, file) => sum + file.removed, 0);
  const count = `${String(files.length)} ${files.length === 1 ? "file" : "files"} changed`;
  return files.length === 0 ? count : `${count}, +${String(added)} −${String(removed)}`;
}
