import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import {
  claimChangeNotificationPresentation,
  collaborationRealtimeClient,
  formatChangeNotificationMessage,
  type CollaborationChangeNotification,
} from "./collaboration-realtime.client.js";

/**
 * Shows ephemeral save/publish awareness peeks via native Umbraco notifications.
 * Does not auto-reload and does not clear COL-04 dirty/editing state.
 */
export class CollaborationChangeNotificationController extends UmbControllerBase {
  #unsub?: () => void;
  #peek?: (message: string) => void;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      this.#peek = notifications
        ? (message: string) => {
            notifications.peek("default", {
              data: {
                headline: "Collaboration",
                message,
              },
            });
          }
        : undefined;
    });

    this.#unsub = collaborationRealtimeClient.onChangeNotification((notification) => {
      this.#present(notification);
    });
  }

  override hostDisconnected(): void {
    this.#unsub?.();
    this.#unsub = undefined;
    super.hostDisconnected();
  }

  #present(notification: CollaborationChangeNotification): void {
    if (!claimChangeNotificationPresentation(notification.eventId)) {
      return;
    }

    const message = formatChangeNotificationMessage(notification);
    this.#peek?.(message);
  }
}
