import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";

/**
 * SK-03: property editor UIs load lazily via manifest `element` imports.
 * Side-effect imports are intentionally omitted so unused editors stay code-split.
 */
export const onInit: UmbEntryPointOnInit = (_host, _extensionRegistry) => {
  // Property editor registration is handled by the bundle manifests.
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
  // no-op
};
