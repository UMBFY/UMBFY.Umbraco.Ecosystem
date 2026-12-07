import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubActivationStatus,
  fetchHubConfigurationList,
  fetchHubPackages,
  fetchHubSummary,
  fetchHubUsageStatistics,
  saveHubUsageStatistics,
  shouldAskForUsageStatistics,
  startHubActivation,
  type HubUsageStatisticsDto,
  type HubAuthConfigProvider,
  type HubPackageDto,
  type HubSummaryDto,
} from "../api/hub.api.js";
import {
  attentionItems,
  dashboardTiles,
  packageInitials,
  packageLicence,
  packageStatus,
  packageUpdate,
  sortPackages,
  type HubAttentionItem,
  type HubTone,
} from "../api/dashboard.js";
import { UMBFY_HUB_PACKAGE_ID } from "../constants.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";
import "../ui/umbfy-hub-package-detail.element.js";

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
  @state() private _connecting = false;
  @state() private _connectError?: string;
  @state() private _usage?: HubUsageStatisticsDto;

  #abort?: AbortController;
  #pollTimer?: number;
  #getConfig?: HubAuthConfigProvider;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    this.#stopPolling();
    super.disconnectedCallback();
  }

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
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  async #connect(): Promise<void> {
    this._connecting = true;
    this._connectError = undefined;
    try {
      const getConfig = await this.#config();
      const started = await startHubActivation(getConfig);
      if (!started.activationUrl) throw new Error("Activation URL was empty.");
      window.open(started.activationUrl, "_blank", "noopener,noreferrer");
      this.#startPolling(getConfig);
    } catch (error) {
      this._connectError = error instanceof Error ? error.message : this.localize.term("umbfyHub_connectError");
      this._connecting = false;
    }
  }

  #startPolling(getConfig: HubAuthConfigProvider): void {
    this.#stopPolling();
    const startedAt = Date.now();
    const maxMs = 16 * 60 * 1000;
    const tick = async () => {
      try {
        const status = await fetchHubActivationStatus(getConfig);
        if (status.isConnected) {
          this.#stopPolling();
          this._connecting = false;
          await this.#load();
          return;
        }
      } catch {
        // keep polling until timeout
      }
      if (Date.now() - startedAt > maxMs) {
        this.#stopPolling();
        this._connecting = false;
        this._connectError = this.localize.term("umbfyHub_connectTimeout");
        return;
      }
      this.#pollTimer = window.setTimeout(() => void tick(), 2500);
    };
    this.#pollTimer = window.setTimeout(() => void tick(), 2500);
  }

  #stopPolling(): void {
    if (this.#pollTimer) {
      window.clearTimeout(this.#pollTimer);
      this.#pollTimer = undefined;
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
          title=${this.localize.term("umbfyHub_dashboardTitle")}
          subtitle=${this.localize.term("umbfyHub_dashboardSubtitle")}
        ></umbfy-hub-header>
        ${this._loading && !this._summary ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
              <uui-button look="primary" label="Try again" @click=${() => void this.#load()}>Try again</uui-button>
            </uui-box>`
          : nothing}
        ${!this._error && this._summary
          ? selected
            ? html`<umbfy-hub-package-detail .package=${selected} @umbfy-package-back=${() => (this._selectedId = undefined)}></umbfy-hub-package-detail>`
            : this.#renderDashboard(this._summary)
          : nothing}
        <umbfy-hub-footer></umbfy-hub-footer>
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
          ${this.#renderAccount(summary)}
          ${this.#renderHelp()}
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
                      ? html`<uui-button look="primary" label=${this.localize.term("umbfyHub_openPortalConnect")} .disabled=${this._connecting}
                          @click=${() => void this.#connect()}>${this.localize.term("umbfyHub_openPortalConnect")}</uui-button>`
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
                      ${pkg.icon
                        ? html`<img class="pkg__icon" src=${pkg.icon} alt="" width="32" height="32" decoding="async" />`
                        : html`<span class="pkg__icon pkg__icon--initials" aria-hidden="true">${packageInitials(pkg.name)}</span>`}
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
      </uui-box>
    `;
  }

  #renderAccount(summary: HubSummaryDto) {
    const connected = Boolean(summary.isConnected);
    // On a development host every feature is already on and no licence applies, so inviting someone
    // to connect here offers to spend a site of their allowance on a machine that never needed one.
    const developmentHost = Boolean(summary.isDevelopmentHost) && !connected;
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_accountTitle")}>
        <p class="account-state">
          <span class="dot dot--${connected ? "positive" : "default"}" aria-hidden="true"></span>
          <strong>${connected ? this.localize.term("umbfyHub_portalConnected") : this.localize.term("umbfyHub_portalNotConnected")}</strong>
        </p>
        <p class="muted">
          ${connected
            ? this.localize.term("umbfyHub_accountConnectedHint")
            : developmentHost
              ? this.localize.term("umbfyHub_accountDevelopmentHint")
              : summary.portalBaseUrl
                ? this.localize.term("umbfyHub_accountNotConnectedHint")
                : this.localize.term("umbfyHub_accountNoPortalHint")}
        </p>
        ${this._connectError ? html`<p role="alert" class="error">${this._connectError}</p>` : nothing}
        ${this._connecting ? html`<p role="status" class="muted">${this.localize.term("umbfyHub_connecting")}</p>` : nothing}
        <div class="stack">
          ${!connected && !developmentHost && summary.portalBaseUrl
            ? html`<uui-button look="primary" label=${this.localize.term("umbfyHub_openPortalConnect")} .disabled=${this._connecting}
                @click=${() => void this.#connect()}>${this.localize.term("umbfyHub_openPortalConnect")}</uui-button>`
            : nothing}
          ${this.#portalLink(summary.portalLicensesUrl, "umbfyHub_openPortalLicenses")}
          ${this.#portalLink(summary.portalUpdatesUrl, "umbfyHub_openPortalUpdates")}
        </div>
        <dl class="facts">
          <dt>${this.localize.term("umbfyHub_summaryHubVersion")}</dt>
          <dd class="mono">${summary.hubVersion}</dd>
          ${summary.installationId ? html`<dt>${this.localize.term("umbfyHub_installationId")}</dt><dd class="mono">${summary.installationId}</dd>` : nothing}
        </dl>
      </uui-box>
    `;
  }

  #portalLink(url: string | null | undefined, term: string) {
    return url
      ? html`<uui-button look="secondary" href=${url} target="_blank" rel="noopener noreferrer" label=${this.localize.term(term)}>${this.localize.term(term)}</uui-button>`
      : nothing;
  }

  #renderHelp() {
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_helpTitle")}>
        <ul class="links">
          <li><a href=${this.#viewHref("support")}><uui-icon name="icon-bug" aria-hidden="true"></uui-icon>${this.localize.term("umbfyHub_reportIssue")}</a></li>
          <li><a href=${this.#viewHref("support")}><uui-icon name="icon-wand" aria-hidden="true"></uui-icon>${this.localize.term("umbfyHub_requestFeature")}</a></li>
          <li><a href=${this.#viewHref("configuration")}><uui-icon name="icon-settings" aria-hidden="true"></uui-icon>${this.localize.term("umbfyHub_navConfiguration")}</a></li>
          ${this._summary?.portalSupportUrl
            ? html`<li><a href=${this._summary.portalSupportUrl} target="_blank" rel="noopener noreferrer"><uui-icon name="icon-chat" aria-hidden="true"></uui-icon>${this.localize.term("umbfyHub_openPortalSupport")}</a></li>`
            : nothing}
        </ul>
      </uui-box>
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
      gap: var(--uui-size-space-5);
      min-height: 100%;
      box-sizing: border-box;
      max-width: 1400px;
    }
    .tiles {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: var(--uui-size-space-4);
    }
    .tile {
      display: grid;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4) var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-left: 4px solid var(--uui-color-border-emphasis);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .tile--positive { border-left-color: var(--uui-color-positive); }
    .tile--warning { border-left-color: var(--uui-color-warning); }
    .tile--danger { border-left-color: var(--uui-color-danger); }
    .tile__label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      text-transform: uppercase;
      letter-spacing: 0.04em;
      font-weight: 600;
    }
    .tile__value { font-size: var(--uui-type-h4-size, 1.4rem); }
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
    .account-state { display: flex; gap: var(--uui-size-space-2); align-items: center; margin: 0 0 var(--uui-size-space-2); }
    .dot { width: 10px; height: 10px; border-radius: 50%; background: var(--uui-color-border-emphasis); }
    .dot--positive { background: var(--uui-color-positive); }
    .muted { color: var(--uui-color-text-alt); margin: 0 0 var(--uui-size-space-4); line-height: 1.45; }
    .error { color: var(--uui-color-danger-standalone); }
    .stack { display: grid; gap: var(--uui-size-space-2); }
    .facts {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: var(--uui-size-space-1) var(--uui-size-space-4);
      margin: var(--uui-size-space-4) 0 0;
      font-size: var(--uui-type-small-size);
    }
    .facts dt { color: var(--uui-color-text-alt); }
    .facts dd { margin: 0; overflow-wrap: anywhere; }
    .mono { font-family: var(--uui-font-family-monospace, monospace); font-size: var(--uui-type-small-size); }
    .links { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--uui-size-space-1); }
    .links a {
      display: flex;
      gap: var(--uui-size-space-3);
      align-items: center;
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border-radius: var(--uui-border-radius);
      color: var(--uui-color-text);
      text-decoration: none;
    }
    .links a:hover { background: var(--uui-color-surface-alt); color: var(--uui-color-interactive); }
    .links a:focus-visible { outline: 2px solid var(--uui-color-focus); }
    .prompt-actions { display: flex; gap: var(--uui-size-space-3); align-items: center; flex-wrap: wrap; }
    .visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
    @media (max-width: 1100px) {
      .columns { grid-template-columns: minmax(0, 1fr); }
    }
    @media (max-width: 760px) {
      .packages thead { display: none; }
      .packages tr { display: grid; grid-template-columns: 1fr auto; gap: var(--uui-size-space-1) var(--uui-size-space-3); padding: var(--uui-size-space-3) 0; border-bottom: 1px solid var(--uui-color-border); }
      .packages td { padding: 0; border: 0; }
      .packages td:first-child { grid-column: 1 / -1; }
    }
  `;
}

export default UmbfyHubOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-overview": UmbfyHubOverviewElement;
  }
}
