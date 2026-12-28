/**
 * Runs the property rules in a block workspace: the block editing modal, and every
 * inline-edited block in a Block List, Block Grid or single block editor.
 *
 * Umbraco instantiates `workspaceContext` extensions once per block workspace — the inline
 * block elements do so explicitly against their own host — so each block instance gets its
 * own runtime and they cannot interfere with one another. That is the whole of the
 * per-instance isolation requirement; this package keeps no instance bookkeeping.
 *
 * Known platform limitation: an inline-edited block inside a Rich Text Editor does not
 * establish a block workspace context, so `workspaceContext` extensions do not run there
 * and rules are not applied. Umbraco's own document property-value user permissions have
 * the same gap. Opening such a block in its editing modal does apply the rules, and the
 * server still enforces every conditional requirement on publish.
 */

import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_BLOCK_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/block";
import { map } from "@umbraco-cms/backoffice/external/rxjs";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbVariantId } from "@umbraco-cms/backoffice/variant";

import { UmbfyPropertyRuleOwnerRuntime, type PropertyRuleDataOwner } from "./owner-runtime.js";
import type { UmbfyApiConfiguration } from "../api/http.js";

export class UmbfyPropertyRulesBlockWorkspaceContext extends UmbControllerBase {
  #runtimes: UmbfyPropertyRuleOwnerRuntime[] = [];

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_BLOCK_WORKSPACE_CONTEXT, (context) => {
      this.#destroyRuntimes();

      if (context === undefined) {
        return;
      }

      const content = context.content as unknown as PropertyRuleDataOwner;
      const settings = context.settings as unknown as PropertyRuleDataOwner;

      // A block element manager carries one variant id, not a set of variant options.
      const variantIds = context.content.variantId.pipe(
        map((variantId) => [variantId ?? UmbVariantId.CreateInvariant()]),
      );

      // The content dataset governs its own properties and may also read the block's
      // settings, which is what the `currentBlockSettings` scope is for.
      this.#runtimes.push(
        new UmbfyPropertyRuleOwnerRuntime(this, {
          owner: content,
          settingsOwner: settings,
          datasetVariantIds: variantIds,
          validationFor: () => context.content.validation,
          configuration: () => this.#configuration(),
          scopeLabel: "block content",
        }),
      );

      // The settings dataset has its own structure, guards and validation controller, so a
      // rule on a settings Element Type governs the settings properties independently.
      this.#runtimes.push(
        new UmbfyPropertyRuleOwnerRuntime(this, {
          owner: settings,
          datasetVariantIds: context.settings.variantId.pipe(
            map((variantId) => [variantId ?? UmbVariantId.CreateInvariant()]),
          ),
          validationFor: () => context.settings.validation,
          configuration: () => this.#configuration(),
          scopeLabel: "block settings",
        }),
      );
    });
  }

  async #configuration(): Promise<UmbfyApiConfiguration> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return auth === undefined ? {} : auth.getOpenApiConfiguration();
  }

  #destroyRuntimes(): void {
    for (const runtime of this.#runtimes) {
      runtime.destroy();
    }
    this.#runtimes = [];
  }

  override destroy(): void {
    this.#destroyRuntimes();
    super.destroy();
  }
}

export { UmbfyPropertyRulesBlockWorkspaceContext as api };
