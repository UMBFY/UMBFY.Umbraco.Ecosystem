/**
 * Runs the property rules in a document workspace.
 *
 * Registered as a `workspaceContext` extension, which Umbraco instantiates per workspace.
 */

import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbVariantId } from "@umbraco-cms/backoffice/variant";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { map } from "@umbraco-cms/backoffice/external/rxjs";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

import { UmbfyPropertyRuleOwnerRuntime, type PropertyRuleDataOwner } from "./owner-runtime.js";
import type { UmbfyApiConfiguration } from "../api/http.js";

export class UmbfyPropertyRulesContentWorkspaceContext extends UmbControllerBase {
  #runtime?: UmbfyPropertyRuleOwnerRuntime;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_CONTENT_WORKSPACE_CONTEXT, (context) => {
      this.#runtime?.destroy();
      this.#runtime = undefined;

      if (context === undefined) {
        return;
      }

      this.#runtime = new UmbfyPropertyRuleOwnerRuntime(this, {
        owner: context as unknown as PropertyRuleDataOwner,

        // Every variant, not only the ones on screen: a conditional requirement has to
        // hold for each culture the editor can publish, and the values for all of them are
        // already in the workspace's own data.
        datasetVariantIds: context.variantOptions.pipe(
          map((options) => (options ?? []).map((option) => UmbVariantId.Create(option))),
        ),

        validationFor: (variantId) => context.getVariantValidationContext(variantId),
        configuration: () => this.#configuration(),
        scopeLabel: "document workspace",
      });
    });
  }

  async #configuration(): Promise<UmbfyApiConfiguration> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return auth === undefined ? {} : auth.getOpenApiConfiguration();
  }

  override destroy(): void {
    this.#runtime?.destroy();
    this.#runtime = undefined;
    super.destroy();
  }
}

export { UmbfyPropertyRulesContentWorkspaceContext as api };
