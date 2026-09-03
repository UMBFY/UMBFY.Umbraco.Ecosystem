import { LitElement, html, css } from "@umbraco-cms/backoffice/external/lit";
import { customElement } from "@umbraco-cms/backoffice/external/lit";

@customElement("umbfy-content-guard-dashboard")
export class ContentGuardDashboardElement extends LitElement {
  static readonly styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }

    h2 {
      margin: 0 0 var(--uui-size-space-4);
    }
  `;

  override render() {
    return html`
      <uui-box headline="Content Guard">
        <p>Content Guard is installed and ready.</p>
      </uui-box>
    `;
  }
}

export default ContentGuardDashboardElement;
