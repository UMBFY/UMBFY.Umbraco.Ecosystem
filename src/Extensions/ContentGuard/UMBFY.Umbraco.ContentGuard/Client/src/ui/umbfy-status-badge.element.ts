import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-status-badge")
export class UmbfyStatusBadgeElement extends UmbLitElement {
  @property({ type: String })
  label = "";

  @property({ type: String })
  color: "positive" | "warning" | "danger" | "default" = "default";

  override render() {
    return html`<uui-tag .color=${this.color}>${this.label}</uui-tag>`;
  }

  static override styles = css`
    :host {
      display: inline-flex;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-status-badge": UmbfyStatusBadgeElement;
  }
}
