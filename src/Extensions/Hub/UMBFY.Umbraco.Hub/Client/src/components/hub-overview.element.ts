import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubPackages,
  fetchHubSummary,
  type HubPackageDto,
  type HubSummaryDto,
} from "../api/hub.api.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";
import "../ui/umbfy-hub-package-card.element.js";
import "../ui/umbfy-hub-package-detail.element.js";

@customElement("umbfy-hub-overview")
export class UmbfyHubOverviewElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _packages: HubPackageDto[] = [];

  @state()
  private _summary?: HubSummaryDto;

  @state()
  private _selectedId?: string;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const getConfig = async () => auth.getOpenApiConfiguration();
      const [packages, summary] = await Promise.all([
        fetchHubPackages(getConfig, this.#abort.signal),
        fetchHubSummary(getConfig, this.#abort.signal),
      ]);

      this._packages = packages.items;
      this._summary = summary;
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._packages = [];
      this._summary = undefined;
    } finally {
      this._loading = false;
    }
  }

  override render() {
    const selected = this._selectedId
      ? this._packages.find((pkg) => pkg.id === this._selectedId)
      : undefined;

    return html`
      <div class="page">
        <umbfy-hub-header
          title=${this.localize.term("umbfyHub_title")}
          subtitle=${this.localize.term("umbfyHub_subtitle")}
        ></umbfy-hub-header>

        ${this._loading
          ? html`<p role="status">${this.localize.term("umbfyHub_loading")}</p>`
          : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
              <uui-button look="primary" @click=${() => void this.#load()}
                >Retry</uui-button
              >
            </uui-box>`
          : nothing}

        ${!this._loading && !this._error && this._summary
          ? html`
              <section class="summary" aria-label="Ecosystem summary">
                <div class="metric">
                  <span class="label">${this.localize.term("umbfyHub_summaryInstalled")}</span>
                  <strong>${this._summary.installedPackageCount}</strong>
                </div>
                <div class="metric">
                  <span class="label">${this.localize.term("umbfyHub_summaryActive")}</span>
                  <strong>${this._summary.activePackageCount}</strong>
                </div>
                <div class="metric">
                  <span class="label">${this.localize.term("umbfyHub_summaryWarnings")}</span>
                  <strong>${this._summary.warningPackageCount}</strong>
                </div>
                <div class="metric">
                  <span class="label">${this.localize.term("umbfyHub_summaryErrors")}</span>
                  <strong>${this._summary.errorPackageCount}</strong>
                </div>
                <div class="metric">
                  <span class="label">${this.localize.term("umbfyHub_summaryHubVersion")}</span>
                  <strong>${this._summary.hubVersion}</strong>
                </div>
              </section>
            `
          : nothing}

        ${!this._loading && !this._error && this._summary?.portalBaseUrl
          ? html`
              <uui-box class="portal">
                <h2>${this.localize.term("umbfyHub_portalActionsTitle")}</h2>
                <p>
                  ${this._summary.isConnected
                    ? html`<strong>${this.localize.term("umbfyHub_portalConnected")}</strong>
                        ${this._summary.organizationId
                          ? html` · Org <span class="mono">${this._summary.organizationId}</span>`
                          : nothing}`
                    : html`<strong>${this.localize.term("umbfyHub_portalNotConnected")}</strong>`}
                </p>
                <p class="hint">${this.localize.term("umbfyHub_portalConnectionHint")}</p>
                <div class="portal-actions" role="group" aria-label=${this.localize.term("umbfyHub_portalActionsTitle")}>
                  ${!this._summary.isConnected && this._summary.portalInstallationsUrl
                    ? html`<uui-button
                        look="primary"
                        href=${this._summary.portalInstallationsUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        label=${this.localize.term("umbfyHub_openPortalConnect")}
                        >${this.localize.term("umbfyHub_openPortalConnect")}</uui-button
                      >`
                    : nothing}
                  ${this._summary.portalLicensesUrl
                    ? html`<uui-button
                        look="secondary"
                        href=${this._summary.portalLicensesUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        label=${this.localize.term("umbfyHub_openPortalLicenses")}
                        >${this.localize.term("umbfyHub_openPortalLicenses")}</uui-button
                      >`
                    : nothing}
                  ${this._summary.portalUpdatesUrl
                    ? html`<uui-button
                        look="secondary"
                        href=${this._summary.portalUpdatesUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        label=${this.localize.term("umbfyHub_openPortalUpdates")}
                        >${this.localize.term("umbfyHub_openPortalUpdates")}</uui-button
                      >`
                    : nothing}
                  ${this._summary.portalSupportUrl
                    ? html`<uui-button
                        look="secondary"
                        href=${this._summary.portalSupportUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        label=${this.localize.term("umbfyHub_openPortalSupport")}
                        >${this.localize.term("umbfyHub_openPortalSupport")}</uui-button
                      >`
                    : nothing}
                </div>
              </uui-box>
            `
          : nothing}

        ${!this._loading && !this._error && selected
          ? html`
              <umbfy-hub-package-detail
                .package=${selected}
                @umbfy-package-back=${() => {
                  this._selectedId = undefined;
                }}
              ></umbfy-hub-package-detail>
            `
          : nothing}

        ${!this._loading && !this._error && !selected
          ? this._packages.length === 0
            ? html`
                <uui-box>
                  <p><strong>${this.localize.term("umbfyHub_emptyPackages")}</strong></p>
                  <p>${this.localize.term("umbfyHub_emptyPackagesDetail")}</p>
                </uui-box>
              `
            : html`
                <section class="grid" aria-label=${this.localize.term("umbfyHub_navPackages")}>
                  ${this._packages.map(
                    (pkg) => html`
                      <umbfy-hub-package-card
                        .package=${pkg}
                        @umbfy-package-select=${(event: CustomEvent<{ id: string }>) => {
                          this._selectedId = event.detail.id;
                        }}
                      ></umbfy-hub-package-card>
                    `,
                  )}
                </section>
              `
          : nothing}

        <umbfy-hub-footer></umbfy-hub-footer>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-6);
      min-height: 100%;
      box-sizing: border-box;
    }

    .summary {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr));
      gap: var(--uui-size-space-3);
    }

    .metric {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .metric .label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .metric strong {
      font-size: var(--uui-type-h4-size, 1.25rem);
    }

    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
      gap: var(--uui-size-space-4);
    }

    .portal h2 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h5-size, 1.1rem);
    }

    .portal .hint {
      color: var(--uui-color-text-alt);
      margin: 0 0 var(--uui-size-space-4);
    }

    .portal-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
    }

    .mono {
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyHubOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-overview": UmbfyHubOverviewElement;
  }
}
