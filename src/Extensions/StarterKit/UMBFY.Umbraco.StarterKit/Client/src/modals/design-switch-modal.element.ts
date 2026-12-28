import { css, html, customElement, nothing } from "@umbraco-cms/backoffice/external/lit";
import { umbFocus } from "@umbraco-cms/backoffice/lit-element";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { DesignSwitchModalData, DesignSwitchModalValue } from "./design-switch-modal.token.js";

/**
 * Asks what to do with the values a picked design leaves empty. Three answers, so Umbraco's own two-button confirm
 * dialog does not fit; Cancel and Escape reject the modal, and the picker then changes nothing.
 */
@customElement("umbfy-sk-design-switch-modal")
export class UmbfySkDesignSwitchModalElement extends UmbModalBaseElement<DesignSwitchModalData, DesignSwitchModalValue> {
  #finish(action: DesignSwitchModalValue["action"]): void {
    this.value = { action };
    this._submitModal();
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;
    const one = data.fields.length === 1;
    return html`<uui-dialog-layout headline=${`Switch to ${data.design}?`}>
      <p>
        ${data.design} does not set ${one ? "this field" : "these fields"}, but your theme has
        ${one ? "a value in it" : "values in them"}:
      </p>
      <ul>
        ${data.fields.map((field) => html`<li><strong>${field.label}</strong>: ${field.value}</li>`)}
      </ul>
      <p>
        You may have set ${one ? "it" : "them"} yourself, or ${one ? "it" : "they"} may be left over from the previous
        design. The theme cannot tell which.
      </p>
      <uui-button slot="actions" id="cancel" label="Cancel" @click=${() => this._rejectModal()}></uui-button>
      <uui-button
        slot="actions"
        id="clear"
        look="secondary"
        label=${one ? "Clear value" : "Clear values"}
        @click=${() => this.#finish("clear")}
      ></uui-button>
      <uui-button
        slot="actions"
        id="keep"
        look="primary"
        color="positive"
        label=${one ? "Keep value" : "Keep values"}
        @click=${() => this.#finish("keep")}
        ${umbFocus()}
      ></uui-button>
    </uui-dialog-layout>`;
  }

  static override styles = [
    css`
      uui-dialog-layout {
        max-inline-size: 60ch;
      }
      p {
        margin: 0;
      }
      ul {
        margin: var(--uui-size-space-4) 0;
        padding-left: var(--uui-size-space-5);
        max-height: 40vh;
        overflow: auto;
      }
    `,
  ];
}

export default UmbfySkDesignSwitchModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-design-switch-modal": UmbfySkDesignSwitchModalElement;
  }
}
