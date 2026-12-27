import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import { CollaborationChangeNotificationController } from "../services/collaboration-change-notification.controller.js";
import { CollaborationRealtimeController } from "../services/collaboration-realtime.client.js";

import { PropertyDiscussionRegistration } from "../services/property-discussion-registration.js";

const fieldActions = new PropertyDiscussionRegistration();
let realtimeController: CollaborationRealtimeController | undefined;
let changeNotificationController: CollaborationChangeNotificationController | undefined;

export const onInit: UmbEntryPointOnInit = (host) => {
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
  fieldActions.stop();
  changeNotificationController?.hostDisconnected();
  changeNotificationController = undefined;
  realtimeController?.hostDisconnected();
  realtimeController = undefined;
};
