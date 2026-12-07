import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchHubPackages, type HubPackageDto } from "../api/hub.api.js";
import { sortPackages } from "../api/dashboard.js";
import { UMBFY_HUB_PACKAGE_ID } from "../constants.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";
import "../ui/umbfy-hub-package-card.element.js";
import "../ui/umbfy-hub-package-detail.element.js";

@customElement("umbfy-hub-packages")
export class UmbfyHubPackagesElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _packages: HubPackageDto[] = [];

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

      const response = await fetchHubPackages(
        async () => auth.getOpenApiConfiguration(),
        this.#abort.signal,
      );
      this._packages = sortPackages(response.items, UMBFY_HUB_PACKAGE_ID);
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._packages = [];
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
          title=${this.localize.term("umbfyHub_navPackages")}
          subtitle=${this.localize.term("umbfyHub_subtitle")}
        ></umbfy-hub-header>

        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
            </uui-box>`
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
    }

    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(18rem, 1fr));
      max-width: 1400px;
      gap: var(--uui-size-space-4);
    }
  `;
}

export default UmbfyHubPackagesElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-packages": UmbfyHubPackagesElement;
  }
}
