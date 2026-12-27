import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import { CollaborationChangeNotificationController } from "../services/collaboration-change-notification.controller.js";
import { CollaborationRealtimeController } from "../services/collaboration-realtime.client.js";

import { legacyInboxRedirect } from "../services/collaboration-dashboard.model.js";
import { PropertyDiscussionRegistration } from "../services/property-discussion-registration.js";

const fieldActions = new PropertyDiscussionRegistration();
let realtimeController: CollaborationRealtimeController | undefined;
let changeNotificationController: CollaborationChangeNotificationController | undefined;

function redirectLegacyInbox(): void {
  const target = legacyInboxRedirect(location.pathname, location.search);
  if (target) history.replaceState(history.state, "", target);
}

export const onInit: UmbEntryPointOnInit = (host) => {
  // Preserve bookmarks to the old inbox without registering a second dashboard.
  redirectLegacyInbox();
  window.addEventListener("changestate", redirectLegacyInbox);
  fieldActions.start();
  // COL-00 manifests load via the bundle export.
  // COL-01: start authenticated transport lifecycle once.
  if (!realtimeController) {
    realtimeController = new CollaborationRealtimeController(host);
  }
  if (!changeNotificationController) {
    changeNotificationController = new CollaborationChangeNotificationController(host);
  }
};

export const onUnload: UmbEntryPointOnUnload = () => {
  window.removeEventListener("changestate", redirectLegacyInbox);
  fieldActions.stop();
  changeNotificationController?.hostDisconnected();
  changeNotificationController = undefined;
  realtimeController?.hostDisconnected();
  realtimeController = undefined;
};
