import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_EM_ICON_SRC, UMBFY_EM_PACKAGE_VERSION } from "../constants.js";

@customElement("umbfy-em-page-header")
export class UmbfyEmPageHeaderElement extends UmbLitElement {
  @property({ type: String })
  heading = "";

  @property({ type: String })
  subtitle = "";

  @property({ type: Boolean, attribute: "show-brand" })
  showBrand = false;

  @property({ type: String, attribute: "package-version" })
  packageVersion = "";

  @property({ type: String, attribute: "refreshed-at" })
  refreshedAt = "";

  override render() {
    return html`
      <header class="header">
        <div class="titles">
          <div class="title-row">
            ${this.showBrand
              ? html`
                  <img
                    class="icon"
                    src=${UMBFY_EM_ICON_SRC}
                    width="36"
                    height="36"
                    alt=""
                    aria-hidden="true"
                    decoding="async"
                  />
                `
              : nothing}
            <div class="title-text">
              <div class="heading-line">
                <h1>${this.heading}</h1>
                ${this.showBrand
                  ? html`<span class="version">v${this.packageVersion || UMBFY_EM_PACKAGE_VERSION}</span>`
                  : nothing}
              </div>
              ${this.subtitle ? html`<p>${this.subtitle}</p>` : nothing}
              ${this.refreshedAt
                ? html`<p class="refreshed" aria-live="polite">Last refreshed: ${this.refreshedAt}</p>`
                : nothing}
            </div>
          </div>
        </div>
        <div class="actions">
          <slot name="actions"></slot>
        </div>
      </header>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .header {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: var(--uui-size-space-4);
      flex-wrap: wrap;
    }

    .titles {
      display: grid;
      gap: var(--uui-size-space-2);
      min-width: min(100%, 18rem);
    }

    .title-row {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-space-3);
    }

    .icon {
      border-radius: var(--uui-border-radius);
      object-fit: cover;
      flex-shrink: 0;
      margin-top: 0.15rem;
    }

    .title-text {
      display: grid;
      gap: var(--uui-size-space-2);
      min-width: 0;
    }

    .heading-line {
      display: flex;
      flex-wrap: wrap;
      align-items: baseline;
      gap: var(--uui-size-space-2);
    }

    .version {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-family: var(--uui-font-family-monospace, monospace);
    }

    h1 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
      line-height: 1.25;
    }

    p {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.5;
      max-width: 48rem;
    }

    .refreshed {
      font-size: var(--uui-type-small-size);
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      align-items: center;
    }

    @media (max-width: 599px) {
      .header {
        flex-direction: column;
      }

      .actions {
        width: 100%;
      }
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-page-header": UmbfyEmPageHeaderElement;
  }
}
