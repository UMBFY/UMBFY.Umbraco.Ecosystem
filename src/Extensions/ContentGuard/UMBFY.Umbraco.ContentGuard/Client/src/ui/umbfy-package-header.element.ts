import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/** The top of a Content Guard page. Inside a content or media item the item itself has the title, so it is `compact` there. */
@customElement("umbfy-package-header")
export class UmbfyPackageHeaderElement extends UmbLitElement {
  @property({ type: String })
  mode: "page" | "compact" = "page";

  @property({ type: String })
  heading = "";

  @property({ type: String })
  subtitle = "";

  override render() {
    return html`
      <header>
        ${this.mode === "page" ? html`<h1>${this.heading}</h1>` : html`<h2>${this.heading}</h2>`}
        ${this.subtitle ? html`<p>${this.subtitle}</p>` : nothing}
      </header>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    h1,
    h2 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
      line-height: 1.3;
    }

    h2 {
      font-size: var(--uui-type-h4-size);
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
    "umbfy-package-header": UmbfyPackageHeaderElement;
  }
}
