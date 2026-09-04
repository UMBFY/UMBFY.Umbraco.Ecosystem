import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import { ContentGuardRealtimeController } from "../services/content-guard-realtime.client.js";

let realtimeController: ContentGuardRealtimeController | undefined;

export const onInit: UmbEntryPointOnInit = (host) => {
  if (!realtimeController) {
    realtimeController = new ContentGuardRealtimeController(host);
  }
};

export const onUnload: UmbEntryPointOnUnload = () => {
  realtimeController?.hostDisconnected();
  realtimeController = undefined;
};
