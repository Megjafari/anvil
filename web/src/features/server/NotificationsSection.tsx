import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useId, useState, type SubmitEvent } from "react";
import {
  fetchNotificationSettings,
  saveNotificationSettings,
  sendTestNotification,
  type NotificationSettings,
} from "../../api/settings";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

const notificationsKey = ["settings", "notifications"];

const kinds: readonly { key: "needsYou" | "done" | "failed"; label: string; hint: string }[] = [
  { key: "needsYou", label: "Needs you", hint: "Claude waits for an answer or a permission" },
  { key: "done", label: "Done", hint: "Claude has finished and is idle" },
  { key: "failed", label: "Failed", hint: "A session could not start or stopped with an error, sent at once" },
];

export function NotificationsSection() {
  const settings = useQuery({ queryKey: notificationsKey, queryFn: ({ signal }) => fetchNotificationSettings(signal) });

  return (
    <section aria-labelledby="notifications" className="flex flex-col gap-3">
      <h2 id="notifications" className={sectionLabelClasses}>
        Notifications
      </h2>
      <ErrorMessage error={settings.error} />
      {/* Keyed so the form starts again from what was saved. */}
      {settings.data && <NotificationsForm key={JSON.stringify(settings.data)} saved={settings.data} />}
    </section>
  );
}

function NotificationsForm({ saved }: { readonly saved: NotificationSettings }) {
  const delayId = useId();
  const [draft, setDraft] = useState(saved);
  const [delay, setDelay] = useState(String(saved.delayMinutes));
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: () => saveNotificationSettings({ ...draft, delayMinutes: Number(delay) }),
    onSuccess: (settings) => { queryClient.setQueryData(notificationsKey, settings); },
  });
  const test = useMutation({ mutationFn: sendTestNotification });
  const delayIsValid = /^\d+$/.test(delay.trim()) && Number(delay) <= 24 * 60;
  const changed = JSON.stringify({ ...draft, delayMinutes: Number(delay) }) !== JSON.stringify(saved);

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    save.mutate();
  };

  return (
    <form onSubmit={submit} className={`${cardClasses} flex flex-col divide-y divide-line/70 text-sm`} noValidate>
      {kinds.map((kind) => (
        <label key={kind.key} className="flex cursor-pointer items-center justify-between gap-4 px-4 py-3">
          <span className="flex flex-col gap-0.5">
            <span className="font-medium">{kind.label}</span>
            <span className="text-xs text-muted">{kind.hint}</span>
          </span>
          <input
            type="checkbox"
            className="size-4 accent-accent"
            checked={draft[kind.key]}
            onChange={(event) => { setDraft({ ...draft, [kind.key]: event.target.checked }); }}
          />
        </label>
      ))}
      <div className="flex items-center justify-between gap-4 px-4 py-3">
        <label htmlFor={delayId} className="flex flex-col gap-0.5">
          <span className="font-medium">Wait before telling you</span>
          <span className="text-xs text-muted">Minutes, so a quick answer from you sends nothing</span>
        </label>
        <input
          id={delayId}
          inputMode="numeric"
          className={`${inputClasses} w-20 text-right font-mono`}
          value={delay}
          onChange={(event) => { setDelay(event.target.value); }}
          aria-invalid={delayIsValid ? undefined : true}
        />
      </div>
      <div className="flex flex-wrap items-center gap-3 px-4 py-3">
        <Button type="submit" disabled={save.isPending || !changed || !delayIsValid}>
          {save.isPending ? "Saving…" : "Save"}
        </Button>
        <Button type="button" disabled={test.isPending} onClick={() => { test.mutate(); }}>
          {test.isPending ? "Sending…" : "Send test"}
        </Button>
        {test.isSuccess && <span className="text-xs text-muted">Sent. Look in Telegram.</span>}
        {!delayIsValid && <span className="text-xs text-danger">The wait is 0 to 1440 minutes.</span>}
      </div>
      <div className="px-4 empty:hidden">
        <ErrorMessage error={save.error ?? test.error} />
      </div>
    </form>
  );
}
