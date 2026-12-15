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
