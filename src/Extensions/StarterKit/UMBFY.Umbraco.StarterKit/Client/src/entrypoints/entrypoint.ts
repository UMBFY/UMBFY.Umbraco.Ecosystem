import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";

/**
 * SK-00 backoffice boundary. Design Studio registration arrives in later phases.
 */
export const onInit: UmbEntryPointOnInit = (_host, _extensionRegistry) => {
  // Intentionally empty: package loading and composer DI are validated in SK-00.
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
  // no-op
};
