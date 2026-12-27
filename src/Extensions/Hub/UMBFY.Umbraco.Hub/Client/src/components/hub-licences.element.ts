import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchHubPackages, fetchHubSummary, type HubPackageDto, type HubSummaryDto } from "../api/hub.api.js";
import { packageLicenceDetails, sortPackages } from "../api/dashboard.js";
import { UMBFY_HUB_PACKAGE_ID } from "../constants.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";
import "../ui/umbfy-hub-account.element.js";

/** The licences of every UMBFY package on this site, and the account they come from. */
@customElement("umbfy-hub-licences")
export class UmbfyHubLicencesElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _packages: HubPackageDto[] = [];
  @state() private _summary?: HubSummaryDto;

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
    const signal = this.#abort.signal;
    this._loading = true;
    this._error = false;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Missing auth context");
      const getConfig = async () => auth.getOpenApiConfiguration();
      const [packages, summary] = await Promise.all([fetchHubPackages(getConfig, signal), fetchHubSummary(getConfig, signal)]);
      this._packages = sortPackages(packages.items.filter((p) => p.id !== UMBFY_HUB_PACKAGE_ID));
      this._summary = summary;
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      if (!signal.aborted) this._loading = false;
    }
  }

  override render() {
    return html`
      <div class="page">
        <umbfy-hub-header
          title=${this.localize.term("umbfyHub_navLicences")}
          subtitle=${this.localize.term("umbfyHub_licencesSubtitle")}
        ></umbfy-hub-header>
        ${this._loading && !this._summary ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
              <uui-button look="primary" label="Try again" @click=${() => void this.#load()}>Try again</uui-button>
            </uui-box>`
          : nothing}
        ${!this._error && this._summary
          ? html`<div class="columns">
              ${this.#renderPackages()}
              <umbfy-hub-account .summary=${this._summary} @umbfy-connected=${() => void this.#load()}></umbfy-hub-account>
            </div>`
          : nothing}
        <umbfy-hub-footer></umbfy-hub-footer>
      </div>
    `;
  }

  #renderPackages() {
    if (this._packages.length === 0) {
      return html`<uui-box><p>${this.localize.term("umbfyHub_emptyPackages")}</p></uui-box>`;
    }
    return html`
      <uui-box>
        <table data-testid="umbfy-licences">
          <thead>
            <tr>
              <th scope="col">${this.localize.term("umbfyHub_packageColumn")}</th>
              <th scope="col">${this.localize.term("umbfyHub_licencesPlan")}</th>
              <th scope="col">${this.localize.term("umbfyHub_licencesState")}</th>
              <th scope="col">${this.localize.term("umbfyHub_licencesSites")}</th>
              <th scope="col"><span class="visually-hidden">${this.localize.term("umbfyHub_actionsColumn")}</span></th>
            </tr>
          </thead>
          <tbody>
            ${this._packages.map((pkg) => {
              const licence = packageLicenceDetails(pkg);
              return html`<tr>
                <th scope="row">${pkg.name}</th>
                <td>${licence.plan ?? "—"}</td>
                <td>
                  ${licence.status
                    ? html`<uui-tag look="secondary" color=${licence.tone}>${licence.status}</uui-tag>`
                    : html`<span class="muted">${this.localize.term(this._summary?.isDevelopmentHost ? "umbfyHub_licencesNotNeeded" : "umbfyHub_licencesNone")}</span>`}
                </td>
                <td>${licence.sites ?? "—"}</td>
                <td class="action">
                  ${licence.manageUrl
                    ? html`<a href=${licence.manageUrl} target="_blank" rel="noopener noreferrer" aria-label=${`${this.localize.term("umbfyHub_licencesManage")} ${pkg.name} (opens in a new tab)`}
                        >${this.localize.term("umbfyHub_licencesManage")}</a
                      >`
                    : nothing}
                </td>
              </tr>`;
            })}
          </tbody>
        </table>
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }
    .page {
      display: grid;
      gap: var(--uui-size-space-5);
      max-width: 1400px;
    }
    .columns {
      display: grid;
      grid-template-columns: minmax(0, 1fr) minmax(16rem, 22rem);
      gap: var(--uui-size-space-5);
      align-items: start;
    }
    uui-box {
      overflow-x: auto;
    }
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: start;
      padding: var(--uui-size-space-3);
      border-bottom: 1px solid var(--uui-color-divider, var(--uui-color-border));
    }
    thead th {
      font-size: var(--uui-type-small-size);
      font-weight: 600;
      color: var(--uui-color-text-alt);
      white-space: nowrap;
    }
    tbody th {
      font-weight: 600;
    }
    tbody tr:last-child > * {
      border-bottom: 0;
    }
    .action {
      text-align: end;
    }
    a {
      color: var(--uui-color-interactive);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .visually-hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip: rect(0 0 0 0);
      white-space: nowrap;
    }
    @media (max-width: 1100px) {
      .columns {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `;
}

export default UmbfyHubLicencesElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-licences": UmbfyHubLicencesElement;
  }
}
