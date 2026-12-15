import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useId, useState, type SubmitEvent } from "react";
import { ApiError } from "../../api/http";
import { fetchTelegramSettings, saveTelegramSettings, type TelegramSettings } from "../../api/settings";
import { Button } from "../../ui/Button";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, inputClasses, sectionLabelClasses } from "../../ui/styles";

const telegramKey = ["settings", "telegram"];

export function TelegramSection() {
  const settings = useQuery({ queryKey: telegramKey, queryFn: ({ signal }) => fetchTelegramSettings(signal) });

  return (
    <section aria-labelledby="telegram" className="flex flex-col gap-3">
      <h2 id="telegram" className={sectionLabelClasses}>
        Telegram
      </h2>
      <ErrorMessage error={settings.error} />
      {settings.data && <TelegramForm key={String(settings.data.userId)} saved={settings.data} />}
    </section>
  );
}

function TelegramForm({ saved }: { readonly saved: TelegramSettings }) {
  const tokenId = useId();
  const userIdId = useId();
  const [token, setToken] = useState("");
  const [userId, setUserId] = useState(saved.userId === null ? "" : String(saved.userId));
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: () => saveTelegramSettings(token.trim(), Number(userId)),
    onSuccess: (settings) => {
      setToken("");
      queryClient.setQueryData(telegramKey, settings);
    },
  });
  const errors = save.error instanceof ApiError ? save.error.validationErrors : {};
  const fieldError = errors.BotToken?.[0] ?? errors.UserId?.[0];
  const canSave = /^\d+$/.test(userId.trim()) && (saved.hasBotToken || token.trim() !== "");

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    save.mutate();
  };

  if (!saved.isEditable) {
    return (
      <p className="text-xs text-muted">
        {saved.hasBotToken
          ? "The bot is set up in the API's environment, so change it there."
          : "The bot is off. This runner cannot keep a bot token, so set Telegram in the API's environment."}
      </p>
    );
  }

  return (
    <form onSubmit={submit} className={`${cardClasses} flex flex-col gap-3 px-4 py-3 text-sm`} noValidate>
      <p className="text-xs text-muted">
        The bot tells you when a session needs you and answers /sessions and /status. Make a bot with @BotFather, then send it a
        message and find your user id at api.telegram.org/bot&lt;token&gt;/getUpdates.
      </p>
      <div className="flex flex-col gap-1.5">
        <div className="flex items-baseline justify-between gap-4">
          <label htmlFor={tokenId} className="font-medium">
            Bot token
          </label>
          <span className={saved.hasBotToken ? "text-muted" : "text-attention"}>{saved.hasBotToken ? "Set" : "Not set"}</span>
        </div>
        <input
          id={tokenId}
          type="password"
          className={inputClasses}
          value={token}
          onChange={(event) => { setToken(event.target.value); }}
          placeholder={saved.hasBotToken ? "Paste a new token to replace it" : "Paste the token from BotFather"}
          autoComplete="off"
          spellCheck={false}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <label htmlFor={userIdId} className="font-medium">
          Your user id
        </label>
        <input
          id={userIdId}
          inputMode="numeric"
          className={`${inputClasses} font-mono`}
          value={userId}
          onChange={(event) => { setUserId(event.target.value); }}
          autoComplete="off"
        />
      </div>
      <div className="flex items-center gap-3">
        <Button type="submit" disabled={save.isPending || !canSave}>
          {save.isPending ? "Saving…" : "Save"}
        </Button>
        {save.isSuccess && <span className="text-xs text-muted">Saved. The bot starts again with it.</span>}
      </div>
      {fieldError ? <p className="text-sm text-danger">{fieldError}</p> : <ErrorMessage error={save.error} />}
    </form>
  );
}
