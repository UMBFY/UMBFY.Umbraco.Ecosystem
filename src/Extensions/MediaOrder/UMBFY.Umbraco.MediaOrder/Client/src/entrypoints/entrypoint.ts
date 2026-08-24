import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import "../components/media-order.element.js";

export const onInit: UmbEntryPointOnInit = (_host, _extensionRegistry) => {
  // Collection sort UI is registered through bundle manifests.
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
  // No runtime cleanup required.
};
