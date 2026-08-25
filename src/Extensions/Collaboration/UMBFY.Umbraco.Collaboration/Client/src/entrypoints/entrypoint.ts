import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";

export const onInit: UmbEntryPointOnInit = () => {
  // COL-00: manifests are registered via the bundle export.
};

export const onUnload: UmbEntryPointOnUnload = () => {
  // no-op
};
