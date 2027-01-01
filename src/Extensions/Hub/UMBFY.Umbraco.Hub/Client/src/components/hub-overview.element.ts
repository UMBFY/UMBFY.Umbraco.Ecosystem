import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_HUB_OPEN_PACKAGE_EVENT } from "../header/header-app.model.js";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubConfigurationList,
  fetchHubPackages,
  fetchHubSummary,
  fetchHubUsageStatistics,
  saveHubUsageStatistics,
  shouldAskForUsageStatistics,
  type HubUsageStatisticsDto,
  type HubAuthConfigProvider,
  type HubPackageDto,
  type HubSummaryDto,
} from "../api/hub.api.js";
import {
  attentionItems,
  dashboardTiles,
  packageLicence,
  packageStatus,
  packageUpdate,
  sortPackages,
  type HubAttentionItem,
  type HubTone,
} from "../api/dashboard.js";
import { packageIcon } from "../ui/package-icon.js";
import { UMBFY_HUB_PACKAGE_ID } from "../constants.js";
import "../ui/umbfy-hub-header.element.js";
import { hubPageStyles } from "../ui/page.js";
import "../ui/umbfy-hub-package-detail.element.js";
import "../ui/umbfy-hub-account.element.js";
import type { UmbfyHubAccountElement } from "../ui/umbfy-hub-account.element.js";

const TAG_COLOR: Record<HubTone, "positive" | "warning" | "danger" | "default"> = {
  positive: "positive",
  warning: "warning",
  danger: "danger",
  default: "default",
};

/**
 * UMBFY dashboard: what is installed, what needs attention, and the UMBFY account, on one screen.
 * Package names come from the registry (never hard-coded).
 */
@customElement("umbfy-hub-overview")
export class UmbfyHubOverviewElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _packages: HubPackageDto[] = [];
  @state() private _summary?: HubSummaryDto;
  @state() private _configurable = new Set<string>();
  @state() private _selectedId?: string;
  @state() private _usage?: HubUsageStatisticsDto;

  #abort?: AbortController;
  #getConfig?: HubAuthConfigProvider;

  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener(UMBFY_HUB_OPEN_PACKAGE_EVENT, this.#onOpenPackage);
    void this.#load();
  }

  override disconnectedCallback(): void {
    window.removeEventListener(UMBFY_HUB_OPEN_PACKAGE_EVENT, this.#onOpenPackage);
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  /** The header app's link to a package, when the dashboard is already open. */
  #onOpenPackage = (event: Event): void => {
    const packageId = (event as CustomEvent<{ packageId?: string }>).detail?.packageId;
    if (packageId && this._packages.some((p) => p.id === packageId)) this._selectedId = packageId;
  };

  async #config(): Promise<HubAuthConfigProvider> {
    if (this.#getConfig) return this.#getConfig;
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    this.#getConfig = async () => auth.getOpenApiConfiguration();
    return this.#getConfig;
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const getConfig = await this.#config();
      const signal = this.#abort.signal;
      const [packages, summary, configuration] = await Promise.all([
        fetchHubPackages(getConfig, signal),
        fetchHubSummary(getConfig, signal),
        fetchHubConfigurationList(getConfig, signal).catch(() => ({ items: [], total: 0 })),
      ]);
      this._packages = sortPackages(packages.items, UMBFY_HUB_PACKAGE_ID);
      this._summary = summary;
      this._configurable = new Set(configuration.items.filter((i) => i.canConfigure).map((i) => i.packageId));
      this._usage = await fetchHubUsageStatistics(getConfig, signal).catch(() => undefined);
      // `?package=` is how the header app links to one package.
      const wanted = new URLSearchParams(window.location.search).get("package");
      if (wanted && this._packages.some((p) => p.id === wanted)) this._selectedId = wanted;
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  #viewHref(view: string): string {
    return new URL(`section/umbfy/view/${view}`, document.baseURI).toString();
  }

  override render() {
    const selected = this._selectedId ? this._packages.find((p) => p.id === this._selectedId) : undefined;
    return html`
      <div class="page">
        <umbfy-hub-header
          heading=${selected?.name ?? this.localize.term("umbfyHub_dashboardTitle")}
          subtitle=${selected?.description ?? this.localize.term("umbfyHub_dashboardSubtitle")}
        >
          ${selected
            ? html`<uui-button
                slot="actions"
                look="outline"
                label=${this.localize.term("umbfyHub_back")}
                @click=${() => (this._selectedId = undefined)}
              ></uui-button>`
            : nothing}
        </umbfy-hub-header>
        ${this._loading && !this._summary ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
              <uui-button look="primary" label="Try again" @click=${() => void this.#load()}>Try again</uui-button>
            </uui-box>`
          : nothing}
        ${!this._error && this._summary
          ? selected
            ? html`<umbfy-hub-package-detail .package=${selected}></umbfy-hub-package-detail>`
            : this.#renderDashboard(this._summary)
          : nothing}
      </div>
    `;
  }

  async #answerUsage(enabled: boolean): Promise<void> {
    try {
      this._usage = await saveHubUsageStatistics(await this.#config(), enabled);
    } catch {
      // Leave the prompt; the administrator can answer in Settings.
    }
  }

  #renderUsagePrompt() {
    if (!shouldAskForUsageStatistics(this._usage)) return nothing;
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_usageAskTitle")}>
        <p class="muted">${this.localize.term("umbfyHub_usageBody")}</p>
        <div class="prompt-actions">
          <uui-button look="primary" label=${this.localize.term("umbfyHub_usageYes")} @click=${() => void this.#answerUsage(true)}>
            ${this.localize.term("umbfyHub_usageYes")}
          </uui-button>
          <uui-button look="secondary" label=${this.localize.term("umbfyHub_usageNo")} @click=${() => void this.#answerUsage(false)}>
            ${this.localize.term("umbfyHub_usageNo")}
          </uui-button>
          <a class="box-link" href=${this.#viewHref("configuration")}>${this.localize.term("umbfyHub_usagePreview")}</a>
        </div>
      </uui-box>
    `;
  }

  #renderDashboard(summary: HubSummaryDto) {
    const attention = attentionItems(this._packages, summary);
    return html`
      ${this.#renderUsagePrompt()}
      <section class="tiles" aria-label=${this.localize.term("umbfyHub_dashboardTitle")}>
        ${dashboardTiles(this._packages, summary).map(
          (t) => html`
            <div class="tile tile--${t.tone}">
              <span class="tile__label">${t.label}</span>
              <strong class="tile__value">${t.value}</strong>
              <span class="tile__detail">${t.detail}</span>
            </div>
          `,
        )}
      </section>

      <div class="columns">
        <div class="main">
          ${this.#renderAttention(attention)}
          ${this.#renderPackages()}
        </div>
        <aside class="side">
          <umbfy-hub-account .summary=${summary} @umbfy-connected=${() => void this.#load()}></umbfy-hub-account>
        </aside>
      </div>
    `;
  }

  #renderAttention(items: HubAttentionItem[]) {
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_attentionTitle")}>
        ${items.length === 0
          ? html`<p class="all-good"><uui-icon name="icon-check" aria-hidden="true"></uui-icon> ${this.localize.term("umbfyHub_attentionNone")}</p>`
          : html`<ul class="attention">
              ${items.map(
                (item) => html`
                  <li class="attention__item attention__item--${item.tone}">
                    <uui-icon name=${item.tone === "danger" ? "icon-alert" : item.tone === "warning" ? "icon-info" : "icon-link"} aria-hidden="true"></uui-icon>
                    <div>
                      <strong>${item.title}</strong>
                      <p>${item.detail}</p>
                    </div>
                    ${item.action === "connect"
                      ? html`<uui-button look="primary" label=${this.localize.term("umbfyHub_openPortalConnect")}
                          @click=${() => void this.renderRoot.querySelector<UmbfyHubAccountElement>("umbfy-hub-account")?.connect()}>${this.localize.term("umbfyHub_openPortalConnect")}</uui-button>`
                      : item.packageId
                        ? html`<uui-button look="secondary" label=${`Details: ${item.title}`} @click=${() => (this._selectedId = item.packageId)}>Details</uui-button>`
                        : nothing}
                  </li>
                `,
              )}
            </ul>`}
      </uui-box>
    `;
  }

  #renderPackages() {
    if (this._packages.length === 0) {
      return html`<uui-box headline=${this.localize.term("umbfyHub_installedTitle")}>
        <p><strong>${this.localize.term("umbfyHub_emptyPackages")}</strong></p>
        <p>${this.localize.term("umbfyHub_emptyPackagesDetail")}</p>
      </uui-box>`;
    }

    const showLicence = this._packages.some((p) => p.licenseStatus?.trim() || p.licensePlan?.trim());
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_installedTitle")}>
        <a slot="header-actions" class="box-link" href=${this.#viewHref("packages")}>${this.localize.term("umbfyHub_viewAllPackages")}</a>
        <div class="table-wrap">
        <table class="packages">
          <thead>
            <tr>
              <th scope="col">${this.localize.term("umbfyHub_packageColumn")}</th>
              <th scope="col">${this.localize.term("umbfyHub_version")}</th>
              <th scope="col">${this.localize.term("umbfyHub_status")}</th>
              <th scope="col">${this.localize.term("umbfyHub_updatesColumn")}</th>
              ${showLicence ? html`<th scope="col">${this.localize.term("umbfyHub_licenceColumn")}</th>` : nothing}
              <th scope="col"><span class="visually-hidden">${this.localize.term("umbfyHub_actionsColumn")}</span></th>
            </tr>
          </thead>
          <tbody>
            ${this._packages.map((pkg) => {
              const status = packageStatus(pkg);
              const update = packageUpdate(pkg);
              const licence = packageLicence(pkg);
              return html`
                <tr>
                  <td>
                    <div class="pkg">
                      ${packageIcon(pkg.name, pkg.icon, "pkg__icon")}
                      <div class="pkg__text">
                        <button type="button" class="pkg__name" @click=${() => (this._selectedId = pkg.id)}>${pkg.name}</button>
                        <span class="pkg__desc">${pkg.description}</span>
                      </div>
                    </div>
                  </td>
                  <td class="mono nowrap">${pkg.version}</td>
                  <td><uui-tag look="secondary" color=${TAG_COLOR[status.tone]}>${status.label}</uui-tag></td>
                  <td class="nowrap"><span class="text text--${update.tone}">${update.label}</span></td>
                  ${showLicence ? html`<td class="nowrap"><span class="text text--${licence.tone === "positive" ? "default" : licence.tone}">${licence.label}</span></td>` : nothing}
                  <td class="row-actions">
                    ${this._configurable.has(pkg.id)
                      ? html`<a class="icon-link" href=${this.#viewHref("configuration")} title=${`${pkg.name}: ${this.localize.term("umbfyHub_navConfiguration")}`}
                          aria-label=${`${pkg.name}: ${this.localize.term("umbfyHub_navConfiguration")}`}><uui-icon name="icon-settings"></uui-icon></a>`
                      : nothing}
                    ${pkg.documentationUrl?.trim()
                      ? html`<a class="icon-link" href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer"
                          title=${`${pkg.name}: ${this.localize.term("umbfyHub_documentation")}`} aria-label=${`${pkg.name}: ${this.localize.term("umbfyHub_documentation")} (opens in a new tab)`}><uui-icon name="icon-book-alt"></uui-icon></a>`
                      : nothing}
                  </td>
                </tr>
              `;
            })}
          </tbody>
        </table>
        </div>
      </uui-box>
    `;
  }

  static override styles = [
    hubPageStyles,
    css`
    .tiles {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: var(--uui-size-space-4);
    }
    .tile {
      display: grid;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4) var(--uui-size-space-5);
      border: 1px solid var(--uui-color-divider-standalone);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .tile--warning .tile__detail { color: var(--uui-color-warning-standalone); }
    .tile--danger .tile__detail { color: var(--uui-color-danger-standalone); }
    .tile__label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }
    .tile__value { font-size: var(--uui-type-h3-size); line-height: 1.3; }
    .tile__detail { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
    .columns {
      display: grid;
      grid-template-columns: minmax(0, 1fr) minmax(16rem, 22rem);
      gap: var(--uui-size-space-5);
      align-items: start;
    }
    .main, .side { display: grid; gap: var(--uui-size-space-5); min-width: 0; }
    .all-good { display: flex; gap: var(--uui-size-space-2); align-items: center; margin: 0; color: var(--uui-color-positive-standalone); }
    .attention { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--uui-size-space-3); }
    .attention__item {
      display: grid;
      grid-template-columns: auto 1fr auto;
      gap: var(--uui-size-space-3);
      align-items: center;
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt);
    }
    .attention__item p { margin: var(--uui-size-space-1) 0 0; color: var(--uui-color-text-alt); }
    .attention__item--danger uui-icon { color: var(--uui-color-danger); }
    .attention__item--warning uui-icon { color: var(--uui-color-warning-standalone); }
    .box-link { color: var(--uui-color-interactive); font-size: var(--uui-type-small-size); }
    .packages { width: 100%; border-collapse: collapse; }
    .packages th {
      text-align: start;
      font-size: var(--uui-type-small-size);
      font-weight: 600;
      color: var(--uui-color-text-alt);
      padding: 0 var(--uui-size-space-3) var(--uui-size-space-2);
      border-bottom: 1px solid var(--uui-color-border);
      white-space: nowrap;
    }
    .packages td {
      padding: var(--uui-size-space-3);
      border-bottom: 1px solid var(--uui-color-divider, var(--uui-color-border));
      vertical-align: middle;
    }
    .packages tr:last-child td { border-bottom: 0; }
    .pkg { display: flex; gap: var(--uui-size-space-3); align-items: center; min-width: 14rem; }
    [hidden] { display: none !important; }
    .pkg__icon { width: 32px; height: 32px; border-radius: 6px; flex-shrink: 0; object-fit: cover; }
    .pkg__icon--initials {
      display: grid;
      place-items: center;
      font-size: 12px;
      font-weight: 700;
      color: var(--uui-color-interactive);
      background: var(--uui-color-surface-alt);
      border: 1px solid var(--uui-color-border);
    }
    .pkg__text { display: grid; gap: 2px; min-width: 0; }
    .pkg__name {
      all: unset;
      cursor: pointer;
      font-weight: 600;
      color: var(--uui-color-text);
    }
    .pkg__name:hover { color: var(--uui-color-interactive-emphasis); text-decoration: underline; }
    .pkg__name:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .pkg__desc {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      display: -webkit-box;
      -webkit-line-clamp: 1;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
    .text--positive { color: var(--uui-color-positive-standalone); }
    .text--warning { color: var(--uui-color-warning-standalone); }
    .text--danger { color: var(--uui-color-danger-standalone); }
    .text--default { color: var(--uui-color-text-alt); }
    .row-actions { white-space: nowrap; text-align: end; }
    .nowrap { white-space: nowrap; }
    .icon-link {
      display: inline-grid;
      place-items: center;
      width: 32px;
      height: 32px;
      border-radius: var(--uui-border-radius);
      color: var(--uui-color-text-alt);
    }
    .icon-link:hover { background: var(--uui-color-surface-alt); color: var(--uui-color-interactive); }
    .icon-link:focus-visible { outline: 2px solid var(--uui-color-focus); }
    .muted { color: var(--uui-color-text-alt); margin: 0 0 var(--uui-size-space-4); line-height: 1.45; }
    .mono { font-family: var(--uui-font-family-monospace, monospace); font-size: var(--uui-type-small-size); }
    .prompt-actions { display: flex; gap: var(--uui-size-space-3); align-items: center; flex-wrap: wrap; }
    .visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
    .table-wrap { overflow-x: auto; }
    @container (max-width: 64rem) {
      .columns { grid-template-columns: minmax(0, 1fr); }
    }
    @container (max-width: 40rem) {
      .pkg { min-width: 0; }
      .packages thead { display: none; }
      .packages tr { display: grid; grid-template-columns: 1fr auto; gap: var(--uui-size-space-1) var(--uui-size-space-3); padding: var(--uui-size-space-3) 0; border-bottom: 1px solid var(--uui-color-border); }
      .packages td { padding: 0; border: 0; }
      .packages td:first-child { grid-column: 1 / -1; }
    }
  `,
  ];
}

export default UmbfyHubOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-overview": UmbfyHubOverviewElement;
  }
}
