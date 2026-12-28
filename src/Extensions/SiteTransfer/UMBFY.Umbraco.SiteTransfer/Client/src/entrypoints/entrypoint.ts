import type { UmbEntryPointOnInit, UmbEntryPointOnUnload } from "@umbraco-cms/backoffice/extension-api";

export const onInit: UmbEntryPointOnInit = (_host, _extensionRegistry) => {
  // Manifests are registered via the bundle; reserved for future ENV phase wiring.
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
};
