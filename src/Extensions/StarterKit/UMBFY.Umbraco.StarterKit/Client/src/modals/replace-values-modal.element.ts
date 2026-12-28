import { css, html, customElement, nothing } from "@umbraco-cms/backoffice/external/lit";
import { umbFocus } from "@umbraco-cms/backoffice/lit-element";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { asHex } from "../shared/theme-swatches.js";
import type { ReplaceValuesModalData, ReplaceValuesModalValue } from "./replace-values-modal.token.js";

/**
 * Asks what to do with the theme's values a picked design or palette would replace. Three answers, so Umbraco's own
 * two-button confirm dialog does not fit; Cancel and Escape reject the modal, and the picker then changes nothing.
 */
@customElement("umbfy-sk-replace-values-modal")
export class UmbfySkReplaceValuesModalElement extends UmbModalBaseElement<ReplaceValuesModalData, ReplaceValuesModalValue> {
  #finish(action: ReplaceValuesModalValue["action"]): void {
    this.value = { action };
    this._submitModal();
  }

  #text(value: string) {
    const hex = asHex(value);
    return html`${hex ? html`<span class="dot" style=${`background:${hex}`} aria-hidden="true"></span>` : nothing}${value || "empty"}`;
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;
    const verb = data.groups.every((g) => g.fields.every((f) => !f.next)) ? "Clear" : "Replace";
    return html`<uui-dialog-layout headline=${`Switch to ${data.name}?`}>
      <p>This changes values your theme has now. Do you want to keep them?</p>
      <div class="groups">
        ${data.groups.map((group) => html`
          <h4>${group.title}</h4>
          <ul>
            ${group.fields.map((f) => html`<li><strong>${f.label}</strong>: ${this.#text(f.value)} → ${this.#text(f.next)}</li>`)}
          </ul>`)}
      </div>
      <uui-button slot="actions" id="cancel" label="Cancel" @click=${() => this._rejectModal()}></uui-button>
      <uui-button
        slot="actions"
        id="replace"
        look="secondary"
        label=${`${verb} values`}
        @click=${() => this.#finish("replace")}
      ></uui-button>
      <uui-button
        slot="actions"
        id="keep"
        look="primary"
        color="positive"
        label="Keep values"
        @click=${() => this.#finish("keep")}
        ${umbFocus()}
      ></uui-button>
    </uui-dialog-layout>`;
  }

  static override styles = [
    css`
      uui-dialog-layout { max-inline-size: 60ch; }
      p { margin: 0; }
      .groups { max-height: 50vh; margin-top: var(--uui-size-space-4); overflow: auto; }
      h4 { margin: var(--uui-size-space-4) 0 var(--uui-size-space-2); }
      h4:first-child { margin-top: 0; }
      ul { margin: 0; padding-left: var(--uui-size-space-5); }
      .dot {
        display: inline-block; width: 0.8em; height: 0.8em; margin-right: 4px; border-radius: 50%;
        box-shadow: inset 0 0 0 1px rgb(0 0 0 / 0.25);
      }
    `,
  ];
}

export default UmbfySkReplaceValuesModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-replace-values-modal": UmbfySkReplaceValuesModalElement;
  }
}
