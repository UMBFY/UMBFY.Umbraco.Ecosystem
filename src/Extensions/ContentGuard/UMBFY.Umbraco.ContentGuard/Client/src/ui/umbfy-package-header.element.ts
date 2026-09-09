import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-brand-mark.element.js";

/**
 * Umbraco-native package/feature header.
 * Hierarchy: small UMBFY mark + package name (secondary), then feature title (primary), then intro.
 */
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

  override render() {
    const compact = this.mode === "compact";
    const heading = compact ? this.feature || this.title : this.feature;

    return html`
      <header class="header ${compact ? "header--compact" : "header--page"}">
        ${compact
          ? nothing
          : html`
              <div class="brand-line">
                <umbfy-brand-mark size="sm" decorative></umbfy-brand-mark>
                <p class="package">${this.title}</p>
              </div>
            `}
        ${heading ? html`<h2 class="feature">${heading}</h2>` : nothing}
        ${this.subtitle
          ? html`<p class="subtitle">${this.subtitle}</p>`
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
      gap: var(--uui-size-space-1);
    }

    .brand-line {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      min-width: 0;
    }

    .package {
      margin: 0;
      font-size: var(--uui-type-small-size);
      letter-spacing: 0.01em;
      color: var(--uui-color-text-alt);
      font-weight: 600;
      line-height: 1.2;
    }

    .feature {
      margin: 0;
      font-size: var(--uui-type-h4-size, 1.25rem);
      font-weight: 600;
      color: var(--uui-color-text);
      line-height: 1.25;
    }

    .header--compact .feature {
      font-size: var(--uui-type-h5-size, 1.1rem);
    }

    .subtitle {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 42rem;
      font-size: var(--uui-type-default-size, 0.9375rem);
      line-height: 1.4;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-package-header": UmbfyPackageHeaderElement;
  }
}
