import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-hub-brand-mark.element.js";

@customElement("umbfy-hub-footer")
export class UmbfyHubFooterElement extends UmbLitElement {
  override render() {
    return html`
      <footer class="footer" aria-label="UMBFY">
        <umbfy-hub-brand-mark size="sm" decorative></umbfy-hub-brand-mark>
        <span class="label">${this.localize.term("umbfyHub_poweredBy")}</span>
      </footer>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      margin-top: auto;
    }

    .footer {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      padding-top: var(--uui-size-space-4);
      border-top: 1px solid var(--uui-color-border);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-footer": UmbfyHubFooterElement;
  }
}
