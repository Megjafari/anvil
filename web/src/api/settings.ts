import { postJson, requestJson, requestWithoutContent } from "./http";

export interface NotificationSettings {
  readonly needsYou: boolean;
  readonly done: boolean;
  readonly failed: boolean;
  // How long a session waits or sits done before Telegram tells you. Failures are sent at once.
  readonly delayMinutes: number;
}

const notificationsPath = "/api/settings/notifications";

export function fetchNotificationSettings(signal?: AbortSignal): Promise<NotificationSettings> {
  return requestJson<NotificationSettings>(notificationsPath, { signal });
}

export function saveNotificationSettings(settings: NotificationSettings): Promise<NotificationSettings> {
  return requestJson<NotificationSettings>(notificationsPath, { ...postJson(settings), method: "PUT" });
}

export function sendTestNotification(): Promise<void> {
  return requestWithoutContent(`${notificationsPath}/test`, postJson());
}

// Whether a bot token is set, never the token itself.
export interface TelegramSettings {
  readonly isEditable: boolean;
  readonly hasBotToken: boolean;
  readonly userId: number | null;
}

const telegramPath = "/api/settings/telegram";

export function fetchTelegramSettings(signal?: AbortSignal): Promise<TelegramSettings> {
  return requestJson<TelegramSettings>(telegramPath, { signal });
}

// An empty bot token keeps the one that is set.
export function saveTelegramSettings(botToken: string, userId: number): Promise<TelegramSettings> {
  return requestJson<TelegramSettings>(telegramPath, { ...postJson({ botToken, userId }), method: "PUT" });
}

// What one session may use. Null keeps the runner's own setting.
export interface SessionLimits {
  readonly cpus: number | null;
  readonly memoryBytes: number | null;
  readonly dockerMemoryBytes: number | null;
  readonly dockerStorageBytes: number | null;
}

const sessionLimitsPath = "/api/settings/sessions";

export function fetchSessionLimits(signal?: AbortSignal): Promise<SessionLimits> {
  return requestJson<SessionLimits>(sessionLimitsPath, { signal });
}

export function saveSessionLimits(limits: SessionLimits): Promise<SessionLimits> {
  return requestJson<SessionLimits>(sessionLimitsPath, { ...postJson(limits), method: "PUT" });
}
