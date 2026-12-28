import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { AuthConfig } from "./media-order-api.js";

export function createAuthConfigLoader(host: UmbLitElement): () => Promise<AuthConfig> {
  return async () => {
    const auth = await host.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      return {
        base: "",
        token: async () => undefined,
        credentials: "include",
      };
    }

    const openApi = auth.getOpenApiConfiguration?.() ?? {
      base: "",
      token: async () => undefined,
      credentials: "include" as RequestCredentials,
    };

    return {
      base: openApi.base ?? "",
      token: openApi.token,
      credentials: openApi.credentials ?? "include",
    };
  };
}
