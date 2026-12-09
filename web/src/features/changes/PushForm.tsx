import { useMutation } from "@tanstack/react-query";
import { useState, type SubmitEvent } from "react";
import { pushSession } from "../../api/sessions";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

export function PushForm({ sessionId, onPushed }: { readonly sessionId: string; readonly onPushed: () => void }) {
  const [message, setMessage] = useState("");
  const push = useMutation({ mutationFn: (text: string) => pushSession(sessionId, text), onSuccess: onPushed });

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    push.mutate(message.trim());
  };

  return (
    <form onSubmit={submit} className={`${cardClasses} flex shrink-0 flex-col gap-3 p-3`}>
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
      <Button type="submit" variant="primary" disabled={push.isPending || !message.trim()}>
        {push.isPending ? "Pushing…" : "Commit and push"}
      </Button>
      <ErrorMessage error={push.error} />
      {push.data && (
        <p role="status" className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-success">
          <span>
            Pushed to <span className="font-mono text-xs">{push.data.branch}</span>
          </span>
          {push.data.pullRequestUrl && (
            <a href={push.data.pullRequestUrl} target="_blank" rel="noreferrer" className="font-medium text-accent underline-offset-4 hover:underline">
              Open pull request
            </a>
          )}
        </p>
      )}
    </form>
  );
}
