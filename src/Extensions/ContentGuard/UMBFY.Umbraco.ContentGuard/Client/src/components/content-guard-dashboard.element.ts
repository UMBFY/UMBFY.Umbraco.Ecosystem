import { html, css } from "@umbraco-cms/backoffice/external/lit";
import { customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-content-guard-dashboard")
export class ContentGuardDashboardElement extends UmbLitElement {
  static override readonly styles = css`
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
      <uui-box headline=${this.localize.term("contentGuard_whereUsed_title")}>
        <p>${this.localize.term("contentGuard_whereUsed_dashboardReady")}</p>
        <p>${this.localize.term("contentGuard_whereUsed_dashboardWhereUsedHint")}</p>
        <p>${this.localize.term("contentGuard_safeDelete_dashboardHint")}</p>
        <p>${this.localize.term("contentGuard_publishGuard_dashboardHint")}</p>
      </uui-box>
    `;
  }
}

export default ContentGuardDashboardElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-dashboard": ContentGuardDashboardElement;
  }
}
