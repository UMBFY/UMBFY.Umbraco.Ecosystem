import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/** The top of every page: its name as in the navigation, one line on what it is for, and its actions on the right. */
@customElement("umbfy-hub-header")
export class UmbfyHubHeaderElement extends UmbLitElement {
  @property({ type: String })
  heading = "";

  @property({ type: String })
  subtitle = "";

  override render() {
    return html`
      <header>
        <div>
          <h1>${this.heading}</h1>
          ${this.subtitle ? html`<p>${this.subtitle}</p>` : nothing}
        </div>
        <slot name="actions"></slot>
      </header>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    header {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
    }

    h1 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
      line-height: 1.3;
    }

    p {
      margin: var(--uui-size-space-1) 0 0;
      max-width: 48rem;
      color: var(--uui-color-text-alt);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-header": UmbfyHubHeaderElement;
  }
}
