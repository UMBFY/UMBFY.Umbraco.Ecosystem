import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-summary-card")
export class UmbfySummaryCardElement extends UmbLitElement {
  @property({ type: String })
  headline = "";

  override render() {
    return html`
      <uui-box>
        ${this.headline
          ? html`<div slot="headline" class="headline">${this.headline}</div>`
          : nothing}
        <div class="body"><slot></slot></div>
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .headline {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-3);
    }

    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-summary-card": UmbfySummaryCardElement;
  }
}
