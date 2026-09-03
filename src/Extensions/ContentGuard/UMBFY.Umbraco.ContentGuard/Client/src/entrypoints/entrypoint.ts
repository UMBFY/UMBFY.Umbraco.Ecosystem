import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";

export const onInit: UmbEntryPointOnInit = (_host) => {
  // CG-00: extension loaded — no runtime services registered yet.
};

export const onUnload: UmbEntryPointOnUnload = () => {
  // CG-00: cleanup — nothing to dispose yet.
};
