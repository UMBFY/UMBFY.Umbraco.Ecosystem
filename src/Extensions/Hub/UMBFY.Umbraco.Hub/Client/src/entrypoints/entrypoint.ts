import type { UmbEntryPointOnInit, UmbEntryPointOnUnload } from "@umbraco-cms/backoffice/extension-api";
import { UmbfyHostedPackagesController } from "../shell/hosted-packages.js";

let packages: UmbfyHostedPackagesController | undefined;

export const onInit: UmbEntryPointOnInit = (host, extensionRegistry) => {
  packages ??= new UmbfyHostedPackagesController(host, extensionRegistry);
};

export const onUnload: UmbEntryPointOnUnload = () => {
  packages?.destroy();
  packages = undefined;
};
