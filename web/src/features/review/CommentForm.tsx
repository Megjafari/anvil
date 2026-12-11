import { useState } from "react";
import type { NewReviewComment } from "../../api/review";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { inputClasses } from "../../ui/styles";
import { useAddReviewComment } from "./reviewQueries";

interface CommentFormProps {
  readonly sessionId: string;
  readonly target: Omit<NewReviewComment, "text">;
  readonly label: string;
  readonly onDone: () => void;
}

// Adds a draft to the review; Claude gets it when you send the review.
export function CommentForm({ sessionId, target, label, onDone }: CommentFormProps) {
  const [text, setText] = useState("");
  const add = useAddReviewComment(sessionId);

  return (
    <form
      className="flex flex-col gap-2 border-y border-line/70 bg-surface p-3 font-sans whitespace-normal"
      onSubmit={(event) => {
        event.preventDefault();
        add.mutate({ ...target, text }, { onSuccess: onDone });
      }}
    >
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="text-muted">{label}</span>
        <textarea
          autoFocus
          required
          rows={3}
          maxLength={2000}
          value={text}
          onChange={(event) => { setText(event.target.value); }}
          className={`${inputClasses} py-2.5`}
        />
      </label>
      <div className="flex gap-2">
        <Button type="submit" variant="primary" size="compact" disabled={add.isPending || !text.trim()}>
          {add.isPending ? "Adding…" : "Add to review"}
        </Button>
        <Button variant="quiet" size="compact" onClick={onDone}>
          Cancel
        </Button>
      </div>
      <ErrorMessage error={add.error} />
    </form>
  );
}
