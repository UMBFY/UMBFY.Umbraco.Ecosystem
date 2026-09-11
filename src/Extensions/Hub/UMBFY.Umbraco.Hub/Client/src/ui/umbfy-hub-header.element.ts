import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-hub-brand-mark.element.js";

@customElement("umbfy-hub-header")
export class UmbfyHubHeaderElement extends UmbLitElement {
  @property({ type: String })
  title = "";

  @property({ type: String })
  subtitle = "";

  override render() {
    return html`
      <header class="header">
        <div class="brand">
          <umbfy-hub-brand-mark size="lg"></umbfy-hub-brand-mark>
          <div class="titles">
            <p class="eyebrow">UMBFY</p>
            ${this.title ? html`<h2 class="title">${this.title}</h2>` : nothing}
          </div>
        </div>
        ${this.subtitle ? html`<p class="subtitle">${this.subtitle}</p>` : nothing}
      </header>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .header {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .brand {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      min-width: 0;
    }

    .titles {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      min-width: 0;
    }

    .eyebrow {
      margin: 0;
      font-size: var(--uui-type-small-size);
      font-weight: 700;
      letter-spacing: 0.06em;
      text-transform: uppercase;
      color: var(--uui-color-text-alt);
    }

    .title {
      margin: 0;
      font-size: var(--uui-type-h3-size, 1.5rem);
      font-weight: 650;
      color: var(--uui-color-text);
      line-height: 1.2;
    }

    .subtitle {
      margin: 0;
      max-width: 44rem;
      color: var(--uui-color-text-alt);
      line-height: 1.45;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-header": UmbfyHubHeaderElement;
  }
}
