import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { removeReviewComment, sendReview, type ReviewComment } from "../../api/review";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { TrashIcon } from "../../ui/icons";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";
import { reviewKey, useReviewComments } from "./reviewQueries";

export function ReviewPanel({ sessionId }: { readonly sessionId: string }) {
  const queryClient = useQueryClient();
  const comments = useReviewComments(sessionId);
  const [text, setText] = useState("");
  const send = useMutation({
    mutationFn: () => sendReview(sessionId, text),
    onSuccess: (all) => {
      queryClient.setQueryData(reviewKey(sessionId), all);
      setText("");
    },
  });
  const drafts = comments.data?.filter((comment) => !comment.sentAt) ?? [];
  const sent = comments.data?.filter((comment) => comment.sentAt) ?? [];

  return (
    <section aria-labelledby="review-heading" className={`${cardClasses} flex shrink-0 flex-col gap-3 p-3`}>
      <div>
        <h2 id="review-heading" className={sectionLabelClasses}>
          Review
        </h2>
        <p className="mt-1 text-sm text-muted">Tap a line in a file to comment on it. Claude gets the comments together when you send them.</p>
      </div>
      {drafts.length > 0 && (
        <ul className="flex flex-col gap-2">
          {drafts.map((comment) => (
            <DraftComment key={comment.id} sessionId={sessionId} comment={comment} />
          ))}
        </ul>
      )}
      <form
        className="flex flex-col gap-2"
        onSubmit={(event) => {
          event.preventDefault();
          send.mutate();
        }}
      >
        <label htmlFor="review-overall" className="text-sm text-muted">
          Overall feedback
        </label>
        <textarea
          id="review-overall"
          rows={2}
          maxLength={2000}
          value={text}
          placeholder="This is unnecessarily complicated. Simplify it."
          onChange={(event) => { setText(event.target.value); }}
          className={`${inputClasses} py-2.5`}
        />
        <div>
          <Button type="submit" variant="primary" disabled={send.isPending || (drafts.length === 0 && !text.trim())}>
            {send.isPending
              ? "Sending…"
              : drafts.length > 0
                ? `Send ${drafts.length === 1 ? "1 comment" : `${String(drafts.length)} comments`} to Claude`
                : "Send to Claude"}
          </Button>
        </div>
        <ErrorMessage error={send.error ?? comments.error} />
        {send.isSuccess && <p role="status" className="text-sm text-success">Sent to Claude.</p>}
      </form>
      {sent.length > 0 && (
        <details className="border-t border-line/70 pt-3">
          <summary className="cursor-pointer text-sm text-muted">Sent earlier ({sent.length})</summary>
          <ul className="mt-2 flex flex-col gap-2">
            {[...sent].reverse().map((comment) => (
              <li key={comment.id} className="text-sm">
                <CommentTarget comment={comment} />
                <p className="break-words whitespace-pre-wrap">{comment.text}</p>
                <p className="text-xs text-muted">Sent {new Date(comment.sentAt ?? comment.createdAt).toLocaleString()}</p>
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}

function DraftComment({ sessionId, comment }: { readonly sessionId: string; readonly comment: ReviewComment }) {
  const queryClient = useQueryClient();
  const remove = useMutation({
    mutationFn: () => removeReviewComment(sessionId, comment.id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: reviewKey(sessionId) }),
  });

  return (
    <li className="flex items-start gap-2 rounded-lg bg-canvas px-3 py-2 text-sm">
      <div className="min-w-0 flex-1">
        <CommentTarget comment={comment} />
        <p className="break-words whitespace-pre-wrap">{comment.text}</p>
        <ErrorMessage error={remove.error} />
      </div>
      <Button
        variant="quiet-danger"
        size="compact"
        aria-label={`Remove comment on ${describeTarget(comment)}`}
        disabled={remove.isPending}
        onClick={() => { remove.mutate(); }}
      >
        <TrashIcon />
      </Button>
    </li>
  );
}

function CommentTarget({ comment }: { readonly comment: ReviewComment }) {
  return (
    <p className="font-mono text-xs break-all text-muted">
      {describeTarget(comment)}
      {comment.code && <span className="block truncate">{comment.code}</span>}
    </p>
  );
}

function describeTarget(comment: ReviewComment): string {
  if (!comment.path) {
    return "Overall";
  }

  return comment.line === null ? comment.path : `${comment.path}:${comment.isRemovedLine ? "removed " : ""}${String(comment.line)}`;
}
