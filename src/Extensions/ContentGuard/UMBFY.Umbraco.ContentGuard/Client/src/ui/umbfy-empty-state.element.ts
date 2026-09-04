import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-empty-state")
export class UmbfyEmptyStateElement extends UmbLitElement {
  @property({ type: String })
  title = "";

  @property({ type: String })
  detail = "";

  override render() {
    return html`
      <uui-box>
        ${this.title ? html`<p><strong>${this.title}</strong></p>` : nothing}
        ${this.detail ? html`<p>${this.detail}</p>` : nothing}
        <slot></slot>
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    p {
      margin: 0 0 var(--uui-size-space-2);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-empty-state": UmbfyEmptyStateElement;
  }
}
