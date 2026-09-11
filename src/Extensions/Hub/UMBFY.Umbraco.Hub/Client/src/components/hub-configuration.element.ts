import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";

@customElement("umbfy-hub-configuration")
export class UmbfyHubConfigurationElement extends UmbLitElement {
  override render() {
    return html`
      <div class="page">
        <umbfy-hub-header
          title=${this.localize.term("umbfyHub_navConfiguration")}
          subtitle=${this.localize.term("umbfyHub_configurationFoundation")}
        ></umbfy-hub-header>
        <uui-box>
          <p>${this.localize.term("umbfyHub_configurationFoundation")}</p>
        </uui-box>
        <umbfy-hub-footer></umbfy-hub-footer>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-6);
      min-height: 100%;
    }
  `;
}

export default UmbfyHubConfigurationElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-configuration": UmbfyHubConfigurationElement;
  }
}
