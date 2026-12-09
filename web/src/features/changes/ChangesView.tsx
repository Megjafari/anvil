import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { fetchSessionDiff, type SessionActivity } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { EmptyState } from "../../ui/EmptyState";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { ChevronRightIcon } from "../../ui/icons";
import { Spinner } from "../../ui/Spinner";
import { cardClasses } from "../../ui/styles";
import { PushForm } from "./PushForm";
import { parseDiff, type FileDiff } from "./parseDiff";

const workingRefreshIntervalMs = 5_000;

interface ChangesViewProps {
  readonly sessionId: string;
  readonly activity: SessionActivity | null;
}

export function ChangesView({ sessionId, activity }: ChangesViewProps) {
  const diff = useQuery({
    queryKey: ["diff", sessionId],
    queryFn: ({ signal }) => fetchSessionDiff(sessionId, signal),
    select: ({ patch, isTruncated }) => ({ files: parseDiff(patch), isTruncated }),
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
            <FileChanges file={file} />
          </li>
        ))}
      </ul>
      {diff.data && diff.data.files.length > 0 && <PushForm sessionId={sessionId} onPushed={() => { void diff.refetch(); }} />}
    </main>
  );
}

function FileChanges({ file }: { readonly file: FileDiff }) {
  const [open, setOpen] = useState(false);

  return (
    <details className="group" onToggle={(event) => { setOpen(event.currentTarget.open); }}>
      <summary className="flex min-h-11 cursor-pointer items-center gap-3 px-3 py-2 select-none">
        <span className="text-muted transition-transform group-open:rotate-90">
          <ChevronRightIcon />
        </span>
        <span className="min-w-0 flex-1 font-mono text-xs break-all">{file.path}</span>
        <span className="flex shrink-0 gap-2 text-xs">
          {file.status !== "Modified" && <span className="text-muted">{file.status}</span>}
          <span className="text-success">+{file.added}</span>
          <span className="text-danger">−{file.removed}</span>
        </span>
      </summary>
      {open && (
        <pre className="overflow-x-auto border-t border-line/70 py-2 font-mono text-xs leading-5">
          <code className="block w-max min-w-full">
            {file.lines.map((line, index) => (
              <span key={index} className={`block px-3 ${lineClasses(line)}`}>
                {line || " "}
              </span>
            ))}
          </code>
        </pre>
      )}
    </details>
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

function summarize(files: readonly FileDiff[]): string {
  const added = files.reduce((sum, file) => sum + file.added, 0);
  const removed = files.reduce((sum, file) => sum + file.removed, 0);
  const count = `${String(files.length)} ${files.length === 1 ? "file" : "files"} changed`;
  return files.length === 0 ? count : `${count}, +${String(added)} −${String(removed)}`;
}
