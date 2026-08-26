import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import { CollaborationRealtimeController } from "../services/collaboration-realtime.client.js";

let realtimeController: CollaborationRealtimeController | undefined;

export const onInit: UmbEntryPointOnInit = (host) => {
  // COL-00 manifests load via the bundle export.
  // COL-01: start authenticated transport lifecycle once.
  if (!realtimeController) {
    realtimeController = new CollaborationRealtimeController(host);
  }
};

export const onUnload: UmbEntryPointOnUnload = () => {
  realtimeController?.hostDisconnected();
  realtimeController = undefined;
};
