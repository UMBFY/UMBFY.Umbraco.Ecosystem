import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-em-empty-state")
export class UmbfyEmEmptyStateElement extends UmbLitElement {
  @property({ type: String })
  heading = "";

  @property({ type: String })
  detail = "";

  override render() {
    return html`
      <div class="empty" role="status">
        <strong>${this.heading}</strong>
        ${this.detail ? html`<p>${this.detail}</p>` : html``}
        <div class="actions"><slot name="actions"></slot></div>
      </div>
    `;
  }

  static override styles = css`
    .empty {
      display: grid;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-divider-standalone);
      background: var(--uui-color-surface);
      border-radius: var(--uui-border-radius);
      text-align: left;
    }

    p {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.5;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-2);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-empty-state": UmbfyEmEmptyStateElement;
  }
}
