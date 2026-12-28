import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { SaveSearchModalData, SaveSearchModalValue } from "./tokens.js";

/** Small dialog that asks for a saved-search name (replaces window.prompt). */
@customElement("umbfy-media-order-save-search-modal")
export class UmbfyMediaOrderSaveSearchModalElement extends UmbModalBaseElement<SaveSearchModalData, SaveSearchModalValue> {
  @state() private _name = "";
  @state() private _touched = false;

  override connectedCallback() {
    super.connectedCallback();
    this._name = this.data?.suggestedName ?? "";
  }

  #submit(event?: Event) {
    event?.preventDefault();
    this._touched = true;
    const name = this._name.trim();
    if (!name || name.length > 100) return;
    this.value = { name };
    this._submitModal();
  }

  override render() {
    const name = this._name.trim();
    const error = this._touched && !name ? "Enter a name." : name.length > 100 ? "Use 100 characters or fewer." : undefined;
    return html`
      <uui-dialog-layout headline="Save search">
        <form @submit=${this.#submit}>
          <uui-label for="name" required>Name</uui-label>
          <uui-input
            id="name"
            label="Saved search name"
            placeholder="For example: Large product photos"
            .value=${this._name}
            maxlength="100"
            @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
          ></uui-input>
          ${error ? html`<p class="error" role="alert">${error}</p>` : html`<p class="hint">Find it later under Collections → Saved searches.</p>`}
        </form>
        <uui-button slot="actions" label="Cancel" @click=${() => this._rejectModal()}>Cancel</uui-button>
        <uui-button slot="actions" look="primary" color="positive" label="Save" @click=${() => this.#submit()}>Save</uui-button>
      </uui-dialog-layout>
    `;
  }

  static override styles = css`
    form {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
      min-width: min(26rem, 80vw);
    }
    .hint {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .error {
      margin: 0;
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyMediaOrderSaveSearchModalElement;
export { UmbfyMediaOrderSaveSearchModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-save-search-modal": UmbfyMediaOrderSaveSearchModalElement;
  }
}
