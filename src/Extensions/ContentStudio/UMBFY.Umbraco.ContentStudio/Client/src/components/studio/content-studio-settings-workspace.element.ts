import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import {
  fetchContentStudioOverview,
  type ContentStudioOverview,
} from "../../api/content-studio-intelligence.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { DestinationRequestGate, studioScopeKey } from "./studio-destination.shared.js";
import "../content-studio-ai-providers.element.js";
import "../content-studio-mappings-settings.element.js";
import "./content-studio-data-protection-readiness.element.js";
import {
  fetchAiKeyRingHealth,
  type AiKeyRingHealth,
} from "../../api/content-studio-ai-connections.api.js";
import { parseSettingsTabFromSearch, type SettingsTab } from "./settings-tabs.js";

/**
 * Studio Settings destination: AI connections, mappings, consent guidance, and light diagnostics.
 */
@customElement("umbfy-content-studio-settings-workspace")
export class ContentStudioSettingsWorkspaceElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _tab: SettingsTab = "ai";

  @state()
  private _overview?: ContentStudioOverview;

  @state()
  private _diagnosticsLoading = false;

  @state()
  private _diagnosticsError?: ContentStudioRequestErrorKind;

  @state()
  private _keyRing?: AiKeyRingHealth;

  @state()
  private _securityLoading = false;

  #studio?: ContentStudioStudioContext;
  #loadKey = "";
  #gate = new DestinationRequestGate();

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading) return;
        const key = studioScopeKey(snapshot);
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        this._overview = undefined;
        this._diagnosticsError = undefined;
        if (this._tab === "diagnostics") {
          void this.#loadDiagnostics();
        }
      });
    });
  }

  override connectedCallback(): void {
    super.connectedCallback();
    const fromQuery = parseSettingsTabFromSearch(globalThis.location?.search ?? "");
    if (fromQuery) {
      this.#selectTab(fromQuery, { syncUrl: false });
    }
  }

  override disconnectedCallback(): void {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #loadDiagnostics(): Promise<void> {
    const studio = this.#studio;
    const req = this.#gate.begin(studio?.createScopeSignal());
    this._diagnosticsLoading = true;
    this._diagnosticsError = undefined;
    this._overview = undefined;

    try {
      const overview = await fetchContentStudioOverview(
        () => this.#authConfig(),
        req.signal,
        undefined,
        this._snapshot?.selectedSiteRootKey,
      );
      if (!req.isCurrent()) return;
      this._overview = overview;
      this._diagnosticsLoading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._diagnosticsError = requestErrorKind(error);
      this._diagnosticsLoading = false;
    }
  }

  #selectTab(tab: SettingsTab, options?: { syncUrl?: boolean }): void {
    this._tab = tab;
    if (options?.syncUrl !== false) {
      this.#syncTabQuery(tab);
    }
    if (tab === "diagnostics" && !this._overview && !this._diagnosticsLoading) {
      void this.#loadDiagnostics();
    }
    if (tab === "security" && !this._keyRing && !this._securityLoading) {
      void this.#loadSecurity();
    }
  }

  #syncTabQuery(tab: SettingsTab): void {
    try {
      const url = new URL(globalThis.location.href);
      if (url.searchParams.get("tab") === tab) return;
      url.searchParams.set("tab", tab);
      globalThis.history.replaceState({}, "", `${url.pathname}${url.search}${url.hash}`);
    } catch {
      /* non-browser / opaque location */
    }
  }

  async #loadSecurity(): Promise<void> {
    const studio = this.#studio;
    const req = this.#gate.begin(studio?.createScopeSignal());
    this._securityLoading = true;
    try {
      const health = await fetchAiKeyRingHealth(() => this.#authConfig(), req.signal);
      if (!req.isCurrent()) return;
      this._keyRing = health;
    } catch {
      if (!req.isCurrent()) return;
      this._keyRing = undefined;
    } finally {
      if (req.isCurrent()) this._securityLoading = false;
    }
  }

  #tabButton(id: SettingsTab, labelKey: string) {
    return html`<uui-tab
      label=${this.localize.term(labelKey)}
      ?active=${this._tab === id}
      @click=${() => this.#selectTab(id)}
      >${this.localize.term(labelKey)}</uui-tab
    >`;
  }

  override render() {
    return html`
      <div class="page" data-testid="cs-settings-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_settingsWorkspaceTitle")}</h1>
        </header>

        <uui-tab-group class="tabs" aria-label=${this.localize.term("contentStudio_settingsWorkspaceTitle")}>
          ${this.#tabButton("ai", "contentStudio_settingsAiSection")}
          ${this.#tabButton("mappings", "contentStudio_settingsMappingsSection")}
          ${this.#tabButton("security", "contentStudio_settingsSecuritySection")}
          ${this.#tabButton("diagnostics", "contentStudio_settingsDiagnosticsSection")}
        </uui-tab-group>

        ${this.#renderBody()}
      </div>
    `;
  }

  #renderBody() {
    switch (this._tab) {
      case "ai":
        return html`<umbfy-content-studio-ai-providers></umbfy-content-studio-ai-providers>`;
      case "mappings":
        return html`<umbfy-content-studio-mappings-settings></umbfy-content-studio-mappings-settings>`;
      case "security":
        return this.#renderSecurity();
      case "diagnostics":
        return this.#renderDiagnostics();
      default:
        return nothing;
    }
  }

  #renderSecurity() {
    if (this._securityLoading && !this._keyRing) {
      return html`<uui-loader></uui-loader>`;
    }
    return html`
      <div class="security">
        <umbfy-content-studio-data-protection-readiness
          expanded
          .health=${this._keyRing}></umbfy-content-studio-data-protection-readiness>
        <uui-box headline=${this.localize.term("contentStudio_settingsSecuritySection")}>
          <p>${this.localize.term("contentStudio_settingsSecurityHelp")}</p>
          <uui-button look="secondary" @click=${() => this.#selectTab("ai")}
            >${this.localize.term("contentStudio_settingsAiSection")}</uui-button
          >
        </uui-box>
      </div>
    `;
  }

  #renderDiagnostics() {
    if (this._diagnosticsLoading && !this._overview) {
      return html`<uui-loader></uui-loader>`;
    }

    if (this._diagnosticsError) {
      const errorTerm =
        this._diagnosticsError === "unauthorized"
          ? "contentStudio_statusUnauthorized"
          : this._diagnosticsError === "forbidden"
            ? "contentStudio_statusForbidden"
            : "contentStudio_statusFailed";
      return html`
        <uui-box>
          <p>${this.localize.term(errorTerm)}</p>
          <uui-button look="secondary" @click=${() => void this.#loadDiagnostics()}
            >${this.localize.term("contentStudio_statusRetry")}</uui-button
          >
        </uui-box>
      `;
    }

    const overview = this._overview;
    if (!overview) {
      return html`<p class="muted">${this.localize.term("contentStudio_studioUnavailable")}</p>`;
    }

    const cultures =
      overview.cultures?.length > 0
        ? overview.cultures.join(", ")
        : this.localize.term("contentStudio_studioCultureEmpty");

    return html`
      <uui-box headline=${this.localize.term("contentStudio_settingsDiagnosticsSection")}>
        <dl class="diagnostics">
          <div>
            <dt>${this.localize.term("contentStudio_statusVersion", overview.version)}</dt>
            <dd>${overview.name} (${overview.packageId})</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_overviewFingerprint")}</dt>
            <dd class="mono">${overview.schemaFingerprint}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_overviewCultures")}</dt>
            <dd>${cultures}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_overviewInventory")}</dt>
            <dd>${overview.inventoryTotal}</dd>
          </div>
        </dl>
      </uui-box>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .page {
        padding: var(--uui-size-space-6);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .tabs {
        margin-bottom: var(--uui-size-space-2);
      }

      .security {
        display: grid;
        gap: var(--uui-size-space-5);
      }

      .diagnostics {
        margin: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }

      .diagnostics div {
        display: grid;
        gap: var(--uui-size-space-1);
        border-bottom: 1px solid var(--uui-color-divider-standalone);
        padding-bottom: var(--uui-size-space-3);
      }

      .diagnostics dt {
        font-weight: 600;
      }

      .diagnostics dd {
        margin: 0;
        color: var(--uui-color-text-alt);
      }

      .mono {
        font-family: var(--uui-font-family-monospace, monospace);
        word-break: break-all;
      }

      .muted {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-settings-workspace": ContentStudioSettingsWorkspaceElement;
  }
}

export default ContentStudioSettingsWorkspaceElement;
export { ContentStudioSettingsWorkspaceElement as element };
