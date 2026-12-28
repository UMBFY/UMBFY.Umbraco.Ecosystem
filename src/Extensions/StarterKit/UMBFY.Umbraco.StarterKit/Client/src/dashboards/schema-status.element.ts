import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  describeSchemaStatus,
  fetchSchemaStatus,
  runSchemaUpgrade,
  type SchemaUpgradeRun,
  type SchemaUpgradeStatus,
} from "../api/starter-sites.api.js";

/**
 * "Installation" (SK-10): shows whether the content structure (document types, Global Configuration,
 * Navigation and Designs folders) matches the installed package, and lets an administrator run the upgrade.
 */
@customElement("umbfy-sk-schema-status")
export class UmbfySchemaStatusElement extends UmbLitElement {
  @property({ attribute: false }) getConfig?: StarterKitAuthConfigProvider;
  @property({ type: Boolean }) canCreate = false;

  @state() private _status?: SchemaUpgradeStatus;
  @state() private _loadError = false;
  @state() private _busy = false;
  @state() private _run?: SchemaUpgradeRun;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    if (!this.getConfig || !this.canCreate) return;
    try {
      this._status = await fetchSchemaStatus(this.getConfig);
      this._loadError = false;
    } catch {
      this._loadError = true;
    }
  }

  async #upgrade(): Promise<void> {
    if (!this.getConfig) return;
    this._busy = true;
    this._run = await runSchemaUpgrade(this.getConfig);
    this._busy = false;
    await this.#load();
  }

  override render() {
    if (!this.canCreate) return html`<uui-box><p class="muted">Only administrators can see the installation status.</p></uui-box>`;
    if (this._loadError) return html`<uui-box><p class="error">The status could not be loaded. Reload the page and try again.</p></uui-box>`;
    const s = this._status;
    if (!s) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    const health = describeSchemaStatus(s);
    return html`
      <uui-box headline="Content structure">
        <div class="notice notice--${health.tone}" role="status">
          <strong>${health.headline}</strong>
          ${health.advice.length ? html`<ul>${health.advice.map((a) => html`<li>${a}</li>`)}</ul>` : nothing}
        </div>
        <dl>
          <dt>Package</dt><dd>${s.packageVersion}</dd>
          <dt>Structure</dt><dd>${s.storedStamp ?? "not installed"}${s.upToDate ? html` <uui-tag color="positive" look="secondary">current</uui-tag>` : nothing}</dd>
          <dt>Global Configuration</dt><dd>${s.websiteSettingsComplete && s.configurationFoldersComplete ? "Organised (Navigation and Designs folders)" : "Not finished"}</dd>
          <dt>Server</dt><dd>${s.serverRole}${s.autoInstall ? " · upgrades automatically on start" : " · automatic upgrades off"}</dd>
          ${s.lastRun ? html`<dt>Last upgrade</dt><dd>${new Date(s.lastRun.at).toLocaleString()} · ${s.lastRun.success ? "finished" : "did not finish"} · ${s.lastRun.changes} change(s)</dd>` : nothing}
        </dl>
        <p class="muted">
          The upgrade adds what this version needs, removes fields and types that nothing uses any more (only when they hold no
          content), and moves menus, headers, footers and themes into their folders. Page content is not changed. The website
          answers "Updating" for the few seconds it takes.
        </p>
        <uui-button look="primary" label="Run upgrade now" ?disabled=${this._busy || !s.canRunHere}
          .state=${this._busy ? "waiting" : this._run ? (this._run.success ? "success" : "failed") : undefined}
          @click=${this.#upgrade}>Run upgrade now</uui-button>
        ${this.#renderRun()}
      </uui-box>
    `;
  }

  #renderRun() {
    const r = this._run ?? this._status?.lastRun ?? undefined;
    if (!r || !r.notes.length) return nothing;
    return html`<details ?open=${!!this._run}><summary>${r.notes.length} note(s) from the ${this._run ? "upgrade" : "last upgrade"}</summary>
      <ul class="notes">${r.notes.map((n) => html`<li><code>${n}</code></li>`)}</ul></details>`;
  }

  static override styles = css`
    :host { display: block; }
    .muted { color: var(--uui-color-text-alt); }
    .error { color: var(--uui-color-danger); }
    .notice { padding: var(--uui-size-space-4) var(--uui-size-space-5); border-radius: var(--uui-border-radius-3, 6px); margin-bottom: var(--uui-size-space-5); }
    .notice ul { margin: var(--uui-size-space-2) 0 0; padding-inline-start: 1.2em; }
    .notice--positive { background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent); border: 1px solid var(--uui-color-positive); }
    .notice--warning { background: color-mix(in srgb, var(--uui-color-warning) 14%, transparent); border: 1px solid var(--uui-color-warning); }
    .notice--danger { background: color-mix(in srgb, var(--uui-color-danger) 10%, transparent); border: 1px solid var(--uui-color-danger); }
    dl { display: grid; grid-template-columns: max-content 1fr; gap: var(--uui-size-space-2) var(--uui-size-space-5); margin: 0 0 var(--uui-size-space-4); }
    dt { font-weight: 600; }
    dd { margin: 0; }
    details { margin-top: var(--uui-size-space-4); }
    .notes code { white-space: normal; word-break: break-word; }
  `;
}

export default UmbfySchemaStatusElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-schema-status": UmbfySchemaStatusElement;
  }
}
