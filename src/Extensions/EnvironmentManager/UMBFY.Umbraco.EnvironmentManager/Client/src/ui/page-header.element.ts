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
          ${this.showBrand
            ? html`
                <div class="brand">
                  <img
                    class="icon"
                    src=${UMBFY_EM_ICON_SRC}
                    width="28"
                    height="28"
                    alt=""
                    aria-hidden="true"
                    decoding="async"
                  />
                  <span class="brand-label">UMBFY Environment Manager</span>
                  <span class="version">${this.packageVersion || UMBFY_EM_PACKAGE_VERSION}</span>
                </div>
              `
            : nothing}
          <h1>${this.heading}</h1>
          ${this.subtitle ? html`<p>${this.subtitle}</p>` : nothing}
          ${this.refreshedAt
            ? html`<p class="refreshed" aria-live="polite">Last refreshed: ${this.refreshedAt}</p>`
            : nothing}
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

    .brand {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      flex-wrap: wrap;
    }

    .icon {
      border-radius: var(--uui-border-radius);
      object-fit: cover;
    }

    .brand-label {
      font-weight: 700;
      font-size: var(--uui-type-small-size);
      letter-spacing: 0.02em;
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
