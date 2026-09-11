import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { HubPackageDto } from "../api/hub.api.js";

type DetailTab = "overview" | "configuration" | "health" | "documentation" | "support";

@customElement("umbfy-hub-package-detail")
export class UmbfyHubPackageDetailElement extends UmbLitElement {
  @property({ attribute: false })
  package?: HubPackageDto;

  @state()
  private _tab: DetailTab = "overview";

  override render() {
    const pkg = this.package;
    if (!pkg) {
      return nothing;
    }

    return html`
      <section class="detail" aria-labelledby="hub-detail-title">
        <div class="toolbar">
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_backToPackages")}
            @click=${() => this.#back()}
          >
            ${this.localize.term("umbfyHub_backToPackages")}
          </uui-button>
        </div>

        <header class="header">
          ${pkg.icon
            ? html`<img class="icon" src=${pkg.icon} alt="" width="48" height="48" decoding="async" />`
            : html`<uui-icon name="icon-box" aria-hidden="true"></uui-icon>`}
          <div>
            <h2 id="hub-detail-title">${pkg.name}</h2>
            <p>${pkg.description}</p>
          </div>
        </header>

        <div class="tabs" role="tablist" aria-label=${pkg.name}>
          ${this.#tabButton("overview", "umbfyHub_overviewTab")}
          ${this.#tabButton("configuration", "umbfyHub_configurationTab")}
          ${this.#tabButton("health", "umbfyHub_healthTab")}
          ${this.#tabButton("documentation", "umbfyHub_documentationTab")}
          ${this.#tabButton("support", "umbfyHub_supportTab")}
        </div>

        <div class="panel" role="tabpanel">
          ${this._tab === "overview" ? this.#renderOverview(pkg) : nothing}
          ${this._tab === "configuration"
            ? html`<p>${this.localize.term("umbfyHub_configUnavailable")}</p>`
            : nothing}
          ${this._tab === "health"
            ? html`<p>${this.localize.term("umbfyHub_healthUnavailable")}</p>`
            : nothing}
          ${this._tab === "documentation" ? this.#renderDocs(pkg) : nothing}
          ${this._tab === "support"
            ? html`<p>${this.localize.term("umbfyHub_supportUnavailable")}</p>`
            : nothing}
        </div>
      </section>
    `;
  }

  #tabButton(tab: DetailTab, labelKey: string) {
    const selected = this._tab === tab;
    return html`
      <uui-button
        role="tab"
        look=${selected ? "primary" : "secondary"}
        aria-selected=${selected ? "true" : "false"}
        label=${this.localize.term(labelKey)}
        @click=${() => {
          this._tab = tab;
        }}
      >
        ${this.localize.term(labelKey)}
      </uui-button>
    `;
  }

  #renderOverview(pkg: HubPackageDto) {
    return html`
      <dl class="facts">
        <div>
          <dt>${this.localize.term("umbfyHub_version")}</dt>
          <dd>${pkg.version}</dd>
        </div>
        <div>
          <dt>${this.localize.term("umbfyHub_status")}</dt>
          <dd>${pkg.status}</dd>
        </div>
        <div class="wide">
          <dt>${this.localize.term("umbfyHub_capabilities")}</dt>
          <dd>
            ${pkg.capabilities.length
              ? html`<ul>
                  ${pkg.capabilities.map((cap) => html`<li>${cap}</li>`)}
                </ul>`
              : this.localize.term("umbfyHub_noCapabilities")}
          </dd>
        </div>
      </dl>
      ${pkg.documentationUrl
        ? html`
            <p>
              <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
                ${this.localize.term("umbfyHub_openDocs")}
              </a>
            </p>
          `
        : nothing}
    `;
  }

  #renderDocs(pkg: HubPackageDto) {
    if (!pkg.documentationUrl) {
      return html`<p>${this.localize.term("umbfyHub_docsUnavailable")}</p>`;
    }

    return html`
      <p>
        <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
          ${this.localize.term("umbfyHub_openDocs")}
        </a>
      </p>
    `;
  }

  #back() {
    this.dispatchEvent(
      new CustomEvent("umbfy-package-back", {
        bubbles: true,
        composed: true,
      }),
    );
  }

  static override styles = css`
    :host {
      display: block;
    }

    .detail {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .header {
      display: flex;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }

    .header h2 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .header p {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 48rem;
    }

    .icon {
      width: 48px;
      height: 48px;
      border-radius: var(--uui-border-radius);
      object-fit: cover;
    }

    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: var(--uui-size-space-4);
      margin: 0;
    }

    .facts .wide {
      grid-column: 1 / -1;
    }

    .facts dt {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .facts dd {
      margin: var(--uui-size-space-1) 0 0;
      font-weight: 600;
    }

    .facts ul {
      margin: 0;
      padding-left: 1.1rem;
      font-weight: 500;
    }

    @media (max-width: 720px) {
      .facts {
        grid-template-columns: 1fr;
      }
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-package-detail": UmbfyHubPackageDetailElement;
  }
}
