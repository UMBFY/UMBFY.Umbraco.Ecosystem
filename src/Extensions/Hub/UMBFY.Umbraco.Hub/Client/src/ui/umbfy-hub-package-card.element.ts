import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { HubPackageDto } from "../api/hub.api.js";
import { formatChecked, packageInitials, packageLicence, packageStatus, packageUpdate } from "../api/dashboard.js";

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
    const status = packageStatus(pkg);
    const update = packageUpdate(pkg);
    const licence = packageLicence(pkg);
    const checked = formatChecked(pkg.updateLastCheckedUtc);

    return html`
      <article class="card" aria-labelledby=${`pkg-${pkg.id}-name`}>
        <div class="top">
          ${pkg.icon
            ? html`<img class="icon" src=${pkg.icon} alt="" width="40" height="40" decoding="async" />`
            : html`<span class="icon icon--initials" aria-hidden="true">${packageInitials(pkg.name)}</span>`}
          <div class="meta">
            <h3 id=${`pkg-${pkg.id}-name`} class="name">${pkg.name}</h3>
            <span class="version">${pkg.version}</span>
          </div>
          <uui-tag class="status" look="secondary" color=${status.tone}>${status.label}</uui-tag>
        </div>
        <p class="description">${pkg.description}</p>
        <dl class="facts">
          <div>
            <dt>Updates</dt>
            <dd class="tone--${update.tone}" title=${checked ?? ""}>${update.label}</dd>
          </div>
          ${licence.label !== "—"
            ? html`<div>
                <dt>Licence</dt>
                <dd class=${licence.tone === "warning" ? "tone--warning" : ""}>${licence.label}</dd>
              </div>`
            : nothing}
        </dl>
        <div class="actions">
          <uui-button look="secondary" label=${`${this.localize.term("umbfyHub_viewPackage")}: ${pkg.name}`} @click=${() => this.#emitSelect()}>
            ${this.localize.term("umbfyHub_viewPackage")}
          </uui-button>
          ${docs
            ? html`<a class="docs" href=${docs} target="_blank" rel="noopener noreferrer"
                aria-label=${`${this.localize.term("umbfyHub_documentation")}: ${pkg.name} (opens in a new tab)`}>
                ${this.localize.term("umbfyHub_documentation")}<uui-icon name="icon-out" aria-hidden="true"></uui-icon></a>`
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
      align-items: center;
      min-width: 0;
    }

    .icon {
      width: 40px;
      height: 40px;
      border-radius: 8px;
      object-fit: cover;
      flex-shrink: 0;
    }

    .icon--initials {
      display: grid;
      place-items: center;
      font-size: 14px;
      font-weight: 700;
      color: var(--uui-color-interactive);
      background: var(--uui-color-surface-alt);
      border: 1px solid var(--uui-color-border);
      box-sizing: border-box;
    }

    .meta {
      display: grid;
      gap: 2px;
      min-width: 0;
      flex: 1;
    }

    .name {
      margin: 0;
      font-size: var(--uui-type-h5-size, 1.1rem);
      font-weight: 650;
      line-height: 1.25;
    }

    .version {
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .description {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.45;
    }

    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: var(--uui-size-space-3);
      margin: 0;
      padding-top: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-divider, var(--uui-color-border));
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

    .tone--positive {
      color: var(--uui-color-positive-standalone);
    }

    .tone--warning {
      color: var(--uui-color-warning-standalone);
    }

    .tone--danger {
      color: var(--uui-color-danger-standalone);
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-4);
      margin-top: auto;
    }

    .docs {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      color: var(--uui-color-interactive);
    }

    .docs:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 2px;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-package-card": UmbfyHubPackageCardElement;
  }
}
