import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { closePreview, fetchPreview, showPreview, type Preview } from "../../api/preview";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

const previewKey = ["preview"] as const;

export function PreviewPanel({ sessionId }: { readonly sessionId: string }) {
  const queryClient = useQueryClient();
  const preview = useQuery({ queryKey: previewKey, queryFn: ({ signal }) => fetchPreview(signal) });
  const [port, setPort] = useState("5173");
  const show = useMutation({
    mutationFn: (chosen: number) => showPreview(sessionId, chosen),
    onSuccess: (shown) => { queryClient.setQueryData(previewKey, shown); },
  });
  const close = useMutation({
    mutationFn: closePreview,
    onSuccess: () => { queryClient.setQueryData<Preview>(previewKey, (old) => old && { ...old, sessionId: null, port: null }); },
  });

  const current = preview.data;
  const shownPort = current?.sessionId === sessionId ? current.port : null;

  return (
    <section aria-labelledby="preview-heading" className={`${cardClasses} flex shrink-0 flex-col gap-2 p-3`}>
      <h2 id="preview-heading" className={sectionLabelClasses}>
        Preview
      </h2>
      <form
        className="flex items-center gap-2"
        onSubmit={(event) => {
          event.preventDefault();
          show.mutate(Number(port));
        }}
      >
        <label htmlFor="preview-port" className="text-sm text-muted">
          Port
        </label>
        <input
          id="preview-port"
          type="number"
          inputMode="numeric"
          min={1}
          max={65535}
          required
          value={port}
          onChange={(event) => { setPort(event.target.value); }}
          className={`${inputClasses} w-28`}
        />
        <Button type="submit" disabled={show.isPending}>
          {show.isPending ? "Showing…" : "Show"}
        </Button>
      </form>
      {shownPort !== null ? (
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
          <span>Port {shownPort} is shown.</span>
          {current?.url ? (
            // noopener: the preview runs the session's code and must not reach this tab.
            <a href={current.url} target="_blank" rel="noopener noreferrer" className="font-medium text-accent underline underline-offset-4">
              Open preview
            </a>
          ) : (
            <span className="text-muted">Set ANVIL_PREVIEW_URL to open it.</span>
          )}
          <Button variant="quiet" size="compact" disabled={close.isPending} onClick={() => { close.mutate(); }}>
            Close
          </Button>
        </div>
      ) : (
        <p className="text-xs text-muted">
          {current?.sessionId
            ? "Another session's preview is open; showing a port here replaces it."
            : "Start the app in the terminal, for example with npm run dev, then show its port."}
        </p>
      )}
      <ErrorMessage error={show.error ?? close.error ?? preview.error} />
    </section>
  );
}
