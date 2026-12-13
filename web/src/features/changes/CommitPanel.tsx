import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type SubmitEvent } from "react";
import { changeFiles, commitSession, fetchPullRequest, pushSession, type PullRequest } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

interface CommitPanelProps {
  readonly sessionId: string;
  readonly stagedCount: number;
  readonly unstagedPaths: readonly string[];
  readonly onChanged: () => void;
}

export function CommitPanel({ sessionId, stagedCount, unstagedPaths, onChanged }: CommitPanelProps) {
  const [message, setMessage] = useState("");
  const stageAll = useMutation({ mutationFn: () => changeFiles(sessionId, "Stage", unstagedPaths), onSuccess: onChanged });
  const commit = useMutation({
    mutationFn: (text: string) => commitSession(sessionId, text),
    onSuccess: () => {
      setMessage("");
      onChanged();
    },
  });
  const queryClient = useQueryClient();
  const pullRequestKey = ["sessions", sessionId, "pull-request"];
  // GitHub allows the token 5,000 requests an hour; two every half minute leaves plenty.
  const pullRequest = useQuery({
    queryKey: pullRequestKey,
    queryFn: ({ signal }) => fetchPullRequest(sessionId, signal),
    refetchInterval: 30_000,
  });
  const push = useMutation({
    mutationFn: () => pushSession(sessionId),
    onSuccess: () => {
      onChanged();
      void queryClient.invalidateQueries({ queryKey: pullRequestKey });
    },
  });

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    commit.mutate(message.trim());
  };

  return (
    <section className={`${cardClasses} flex shrink-0 flex-col gap-3 p-3`}>
      <form onSubmit={submit} className="flex flex-col gap-3">
        <label htmlFor="commit-message" className={sectionLabelClasses}>
          Commit message
        </label>
        <textarea
          id="commit-message"
          rows={2}
          value={message}
          onChange={(event) => { setMessage(event.target.value); }}
          className={`${inputClasses} py-2.5`}
        />
        <div className="flex flex-wrap gap-2">
          <Button type="submit" variant="primary" disabled={commit.isPending || stagedCount === 0 || !message.trim()}>
            {commit.isPending ? "Committing…" : `Commit ${String(stagedCount)} staged ${stagedCount === 1 ? "file" : "files"}`}
          </Button>
          {unstagedPaths.length > 0 && (
            <Button disabled={stageAll.isPending} onClick={() => { stageAll.mutate(); }}>
              Stage all
            </Button>
          )}
        </div>
        <ErrorMessage error={commit.error ?? stageAll.error} />
        {commit.isSuccess && <p role="status" className="text-sm text-success">Committed.</p>}
      </form>
      <div className="flex flex-col gap-2 border-t border-line/70 pt-3">
        <Button disabled={push.isPending} onClick={() => { push.mutate(); }}>
          {push.isPending ? "Pushing…" : "Push branch"}
        </Button>
        <ErrorMessage error={push.error} />
        {push.data && (
          <p role="status" className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-success">
            <span>
              Pushed to <span className="font-mono text-xs">{push.data.branch}</span>
            </span>
            {push.data.pullRequestUrl && pullRequest.data?.state !== "Open" && (
              <a href={push.data.pullRequestUrl} target="_blank" rel="noreferrer" className="font-medium text-accent underline-offset-4 hover:underline">
                Open pull request
              </a>
            )}
          </p>
        )}
        {pullRequest.data && <PullRequestStatus pullRequest={pullRequest.data} />}
        {pullRequest.isError && <p className="text-xs text-muted">GitHub could not say whether the branch has a pull request.</p>}
      </div>
    </section>
  );
}

const stateClasses: Record<PullRequest["state"], string> = {
  Open: "text-success",
  Merged: "text-accent",
  Closed: "text-muted",
};

const checkLabels: Record<PullRequest["checks"], { readonly label: string; readonly className: string } | null> = {
  None: null,
  Pending: { label: "Checks running", className: "text-attention" },
  Passing: { label: "Checks passed", className: "text-success" },
  Failing: { label: "Checks failed", className: "text-danger" },
  Unknown: { label: "Checks unknown", className: "text-muted" },
};

function PullRequestStatus({ pullRequest }: { readonly pullRequest: PullRequest }) {
  const checks = checkLabels[pullRequest.checks];

  return (
    <div aria-label="Pull request" role="group" className="flex flex-col gap-1 text-sm">
      <a href={pullRequest.url} target="_blank" rel="noreferrer" className="truncate font-medium text-accent underline-offset-4 hover:underline">
        #{pullRequest.number} {pullRequest.title}
      </a>
      <p className="flex flex-wrap gap-x-2 text-xs">
        <span className={stateClasses[pullRequest.state]}>{pullRequest.state}</span>
        {checks && (
          <>
            <span aria-hidden="true" className="text-muted">·</span>
            <span className={checks.className}>{checks.label}</span>
          </>
        )}
      </p>
    </div>
  );
}
