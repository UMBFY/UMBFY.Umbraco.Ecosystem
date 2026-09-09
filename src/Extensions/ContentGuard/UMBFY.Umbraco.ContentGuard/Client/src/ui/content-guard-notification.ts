import type { UmbNotificationColor } from "@umbraco-cms/backoffice/notification";

/**
 * Shared Umbraco notification peek helper (U17/U18).
 * Correct signature: peek(color, { data: { headline, message } }).
 * Never pass a single object — that leaves layout `data` undefined and crashes on `headline`.
 */
export type ContentGuardNotificationPeek = {
  peek: (
    color: UmbNotificationColor,
    options: { data: { headline: string; message: string } },
  ) => unknown;
};

export function peekContentGuardNotification(
  notifications: ContentGuardNotificationPeek | undefined | null,
  color: UmbNotificationColor,
  headline: string,
  message: string,
): boolean {
  if (!notifications || typeof notifications.peek !== "function") {
    return false;
  }
  if (!headline.trim() || !message.trim()) {
    return false;
  }
  try {
    notifications.peek(color, {
      data: {
        headline,
        message,
      },
    });
    return true;
  } catch {
    return false;
  }
}
