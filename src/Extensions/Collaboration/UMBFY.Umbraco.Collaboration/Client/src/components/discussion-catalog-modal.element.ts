import { css, html, customElement, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { DiscussionTarget } from "../services/discussion-inbox.model.js";
import "./discussion-conversation.element.js";

@customElement("umbfy-discussion-catalog-modal")
export class DiscussionCatalogModalElement extends UmbModalBaseElement<DiscussionTarget, { updated: boolean }> {
  #updated = false;
  #close = (): void => {
    this.value = { updated: this.#updated }; this._submitModal();
  };
  override render() {
    if (!this.data) return nothing;
    return html`<umb-body-layout headline=${this.data.task ? "Task details" : "Discussion details"}>
      <div class="body"><umbfy-discussion-conversation .target=${this.data}
        @discussion-updated=${() => { this.#updated = true; }} @discussion-navigate=${this.#close}></umbfy-discussion-conversation></div>
      <uui-button slot="actions" look="primary" label="Close discussion" @click=${this.#close}>Close</uui-button>
    </umb-body-layout>`;
  }
  static override styles = css`.body { padding: var(--uui-size-space-3); box-sizing: border-box; min-width: 0; }`;
}
export default DiscussionCatalogModalElement;
export { DiscussionCatalogModalElement as element };
