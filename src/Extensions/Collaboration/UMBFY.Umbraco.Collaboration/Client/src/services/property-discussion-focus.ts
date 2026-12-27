import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { matchesFieldAnchor } from "./property-discussion.model.js";
import { UMB_PROPERTY_CONTEXT, UMB_PROPERTY_DATASET_CONTEXT, type UmbPropertyContext, type UmbPropertyDatasetContext } from "@umbraco-cms/backoffice/property";

/** Native property extension: scroll only the editor returned by its own public context. */
export class PropertyDiscussionFocus extends UmbControllerBase {
  #property?: UmbPropertyContext;
  #dataset?: UmbPropertyDatasetContext;
  #focused = false;

  constructor(host: UmbControllerHost) {
    super(host);
    if (!location.hash.includes("collaborationField=")) return;
    this.consumeContext(UMB_PROPERTY_CONTEXT, context => {
      this.#property = context;
      this.observe(context?.alias, () => this.#focus(), "field-alias");
      this.observe(context?.variantId, () => this.#focus(), "field-variant");
      this.observe(context?.editor, () => this.#focus(), "field-editor");
    });
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, context => {
      this.#dataset = context;
      this.#focus();
    });
  }

  #focus(): void {
    if (this.#focused) return;
    const hash = new URLSearchParams(location.hash.slice(1));
    const dataset = this.#dataset;
    const property = this.#property;
    const editor = property?.getEditor();
    const variant = property?.getVariantId();
    const resource = dataset?.getUnique();
    const alias = property?.getAlias();
    if (!dataset || !editor || !variant || !resource || !alias ||
        !["document", "media"].includes(dataset.getEntityType()) ||
        !matchesFieldAnchor(hash, resource, alias, variant.culture, variant.segment)) return;
    this.#focused = true;
    // Native editor can be a custom element; scrolling is safe without changing its value.
    requestAnimationFrame(() => { if (editor.isConnected) editor.scrollIntoView({ block: "center", behavior: "instant" }); });
  }
}
export { PropertyDiscussionFocus as api };
