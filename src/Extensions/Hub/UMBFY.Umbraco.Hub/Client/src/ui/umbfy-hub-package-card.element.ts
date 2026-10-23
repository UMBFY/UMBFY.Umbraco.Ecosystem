import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { describeUpdateStatus, type HubPackageDto } from "../api/hub.api.js";

@customElement("umbfy-hub-package-card")
export class UmbfyHubPackageCardElement extends UmbLitElement {
  @property({ attribute: false })
  package?: HubPackageDto;

  override render() {
    const pkg = this.package;
    if (!pkg) {
      return nothing;
    }

    const docs = pkg.documentationUrl?.trim();

    return html`
      <article class="card" aria-labelledby=${`pkg-${pkg.id}-name`}>
        <div class="top">
          ${pkg.icon
            ? html`<img class="icon" src=${pkg.icon} alt="" width="40" height="40" decoding="async" />`
            : html`<uui-icon class="fallback" name="icon-box" aria-hidden="true"></uui-icon>`}
          <div class="meta">
            <h3 id=${`pkg-${pkg.id}-name`} class="name">${pkg.name}</h3>
            <p class="description">${pkg.description}</p>
          </div>
        </div>
        <dl class="facts">
          <div>
            <dt>${this.localize.term("umbfyHub_version")}</dt>
            <dd>${pkg.version}</dd>
          </div>
          <div>
            <dt>${this.localize.term("umbfyHub_status")}</dt>
            <dd><span class="status status--${pkg.status.toLowerCase()}">${pkg.status}</span></dd>
          </div>
          ${pkg.updateStatusAvailable === false
            ? html`
                <div class="wide">
                  <dt>Updates</dt>
                  <dd>Update status unavailable${pkg.updateLastCheckedUtc ? ` · Last checked ${pkg.updateLastCheckedUtc}` : ""}</dd>
                </div>
              `
            : pkg.updateStatus
              ? html`
                  <div>
                    <dt>Updates</dt>
                    <dd>
                      ${pkg.securityUpdateAvailable ? "Security update · " : ""}${describeUpdateStatus(pkg.updateStatus)}
                      ${pkg.latestCompatibleVersion && pkg.latestCompatibleVersion !== pkg.version
                        ? ` · ${pkg.version} → ${pkg.latestCompatibleVersion}`
                        : ""}
                    </dd>
                  </div>
                `
              : nothing}
        </dl>
        ${pkg.capabilities.length
          ? html`
              <ul class="caps" aria-label=${this.localize.term("umbfyHub_capabilities")}>
                ${pkg.capabilities.map((cap) => html`<li>${cap}</li>`)}
              </ul>
            `
          : nothing}
        <div class="actions">
          <uui-button
            look="primary"
            color="default"
            label=${this.localize.term("umbfyHub_viewPackage")}
            @click=${() => this.#emitSelect()}
          >
            ${this.localize.term("umbfyHub_viewPackage")}
          </uui-button>
          ${docs
            ? html`
                <uui-button
                  look="secondary"
                  href=${docs}
                  target="_blank"
                  rel="noopener noreferrer"
                  label=${this.localize.term("umbfyHub_documentation")}
                >
                  ${this.localize.term("umbfyHub_documentation")}
                </uui-button>
              `
            : nothing}
        </div>
      </article>
    `;
  }

  #emitSelect() {
    if (!this.package) {
      return;
    }
    this.dispatchEvent(
      new CustomEvent("umbfy-package-select", {
        detail: { id: this.package.id },
        bubbles: true,
        composed: true,
      }),
    );
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
    }

    .card {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .top {
      display: flex;
      gap: var(--uui-size-space-3);
      align-items: flex-start;
      min-width: 0;
    }

    .icon {
      width: 40px;
      height: 40px;
      border-radius: var(--uui-border-radius);
      object-fit: cover;
      flex-shrink: 0;
    }

    .fallback {
      font-size: 2rem;
      color: var(--uui-color-text-alt);
    }

    .meta {
      min-width: 0;
    }

    .name {
      margin: 0 0 var(--uui-size-space-1);
      font-size: var(--uui-type-h5-size, 1.1rem);
      font-weight: 650;
      line-height: 1.25;
    }

    .description {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.4;
    }

    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: var(--uui-size-space-3);
      margin: 0;
    }

    .facts dt {
      margin: 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .facts dd {
      margin: var(--uui-size-space-1) 0 0;
      font-weight: 600;
    }

    .status--warning {
      color: var(--uui-color-warning);
    }

    .status--error {
      color: var(--uui-color-danger);
    }

    .caps {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      list-style: none;
      margin: 0;
      padding: 0;
    }

    .caps li {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: 0.15rem 0.45rem;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-top: auto;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-package-card": UmbfyHubPackageCardElement;
  }
}
