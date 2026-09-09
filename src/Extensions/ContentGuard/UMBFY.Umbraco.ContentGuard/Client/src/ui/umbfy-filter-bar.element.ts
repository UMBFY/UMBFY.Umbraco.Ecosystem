import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-filter-bar")
export class UmbfyFilterBarElement extends UmbLitElement {
  override render() {
    return html`<div class="bar" role="group"><slot></slot></div>`;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .bar {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      align-items: end;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-filter-bar": UmbfyFilterBarElement;
  }
}
