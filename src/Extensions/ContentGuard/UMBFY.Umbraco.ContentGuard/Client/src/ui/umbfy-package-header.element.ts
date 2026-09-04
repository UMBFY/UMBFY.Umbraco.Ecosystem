import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-brand-mark.element.js";

@customElement("umbfy-package-header")
export class UmbfyPackageHeaderElement extends UmbLitElement {
  @property({ type: String })
  mode: "page" | "compact" = "page";

  @property({ type: String })
  title = "";

  @property({ type: String })
  subtitle = "";

  @property({ type: String })
  feature = "";

  @property({ type: Boolean, attribute: "show-attribution" })
  showAttribution = false;

  override render() {
    const compact = this.mode === "compact";
    return html`
      <header class="header ${compact ? "header--compact" : "header--page"}">
        <div class="brand-row">
          <umbfy-brand-mark size=${compact ? "sm" : "md"} decorative></umbfy-brand-mark>
          <div class="text">
            ${compact
              ? html`<h2 class="title">${this.title}</h2>`
              : html`
                  <p class="package">${this.title}</p>
                  ${this.feature
                    ? html`<h2 class="feature">${this.feature}</h2>`
                    : nothing}
                `}
            ${this.subtitle
              ? html`<p class="subtitle">${this.subtitle}</p>`
              : nothing}
          </div>
        </div>
        ${this.showAttribution && !compact
          ? html`<p class="attribution">
              ${this.localize.term("contentGuard_brand_poweredBy")}
            </p>`
          : nothing}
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
      gap: var(--uui-size-space-2);
    }

    .brand-row {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-space-3);
      min-width: 0;
    }

    .text {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      min-width: 0;
    }

    .package {
      margin: 0;
      font-size: var(--uui-type-small-size);
      letter-spacing: 0.02em;
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }

    .feature,
    .title {
      margin: 0;
      font-size: var(--uui-type-h4-size, 1.25rem);
      font-weight: 600;
      color: var(--uui-color-text);
      line-height: 1.25;
    }

    .header--compact .title {
      font-size: var(--uui-type-h5-size, 1.1rem);
    }

    .subtitle {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 42rem;
    }

    .attribution {
      margin: var(--uui-size-space-1) 0 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      opacity: 0.85;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-package-header": UmbfyPackageHeaderElement;
  }
}
