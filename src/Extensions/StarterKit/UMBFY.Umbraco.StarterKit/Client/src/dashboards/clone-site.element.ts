import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  cloneSite,
  fetchProvisionableSites,
  splitList,
  type ProvisionableSite,
  type SiteCloneResponse,
} from "../api/starter-sites.api.js";

/**
 * "Clone a website" (SK-08.5): copies a website's pages and its own settings (Navigation and Designs
 * included) as a new, independent website, with optional domains and an editor group.
 */
@customElement("umbfy-sk-clone-site")
export class UmbfyCloneSiteElement extends UmbLitElement {
  @property({ attribute: false }) getConfig?: StarterKitAuthConfigProvider;
  @property({ type: Boolean }) canCreate = false;

  @state() private _sites?: ProvisionableSite[];
  @state() private _loadError = false;
  @state() private _source = "";
  @state() private _name = "";
  @state() private _hosts = "";
  @state() private _primary = "";
  @state() private _staging = "";
  @state() private _editorGroup = true;
  @state() private _busy = false;
  @state() private _result?: SiteCloneResponse;

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    if (!this.getConfig || !this.canCreate) return;
    try {
      this._sites = await fetchProvisionableSites(this.getConfig);
      if (this._sites[0]) this.#select(this._sites[0].homeKey);
    } catch {
      this._loadError = true;
    }
  }

  get #site(): ProvisionableSite | undefined {
    return this._sites?.find((s) => s.homeKey === this._source);
  }

  #select(key: string): void {
    const previous = this.#site;
    this._source = key;
    if (!this._name || (previous && this._name === `${previous.name} copy`)) this._name = `${this.#site?.name ?? "Website"} copy`;
    this._result = undefined;
  }

  async #clone(): Promise<void> {
    if (!this.getConfig || !this._source || !this._name.trim()) return;
    this._busy = true;
    this._result = undefined;
    this._result = await cloneSite(this.getConfig, {
      sourceHomeKey: this._source,
      siteName: this._name.trim(),
      hostnames: splitList(this._hosts),
      primaryDomain: this._primary.trim() || undefined,
      stagingDomains: splitList(this._staging),
      createEditorGroup: this._editorGroup,
    });
    this._busy = false;
    if (this._result.success && this.getConfig) {
      try {
        this._sites = await fetchProvisionableSites(this.getConfig);
      } catch {
        // The list refreshes on the next visit.
      }
    }
  }

  #open(key: string): void {
    window.location.assign(new URL(`section/content/workspace/document/edit/${key}`, document.baseURI).toString());
  }

  override render() {
    if (!this.canCreate) {
      return html`<uui-box><p class="muted">Only administrators can copy websites.</p></uui-box>`;
    }
    if (this._loadError) {
      return html`<uui-box><p class="error">The websites could not be loaded. Reload the page and try again.</p></uui-box>`;
    }
    if (!this._sites) {
      return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    }
    if (this._sites.length === 0) {
      return html`<uui-box><p class="muted">There is no website to copy yet. Create one first.</p></uui-box>`;
    }
    const site = this.#site;
    return html`
      <uui-box headline="1. Choose the website to copy">
        <div class="sites" role="radiogroup" aria-label="Websites">
          ${this._sites.map(
            (s) => html`
              <button type="button" class="site ${s.homeKey === this._source ? "selected" : ""}" role="radio"
                aria-checked=${s.homeKey === this._source} @click=${() => this.#select(s.homeKey)}>
                <strong>${s.name}</strong>
                <span class="muted">${s.pages} pages${s.domains.length ? html` · ${s.domains.join(", ")}` : nothing}</span>
              </button>
            `,
          )}
        </div>
        <p class="muted">
          The copy gets its own pages and its own settings: company details, menus, headers, footers and themes (its
          Navigation and Designs folders). Links between its pages point to the copies. Images stay shared, and the
          original website is not changed.
        </p>
      </uui-box>

      <uui-box headline="2. Name and domains">
        <div class="fields">
          <uui-form-layout-item>
            <uui-label slot="label" for="clone-name" required>Site name</uui-label>
            <uui-input id="clone-name" .value=${this._name} maxlength="100" required
              @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="clone-hosts">Domains (optional)</uui-label>
            <span slot="description">One or more, separated by commas, e.g. example.com, www.example.com. A domain can only belong to one website.</span>
            <uui-input id="clone-hosts" .value=${this._hosts} placeholder="www.example.com"
              @input=${(e: Event) => (this._hosts = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="clone-primary">Primary domain (optional)</uui-label>
            <span slot="description">The address search engines should use, e.g. https://www.example.com. Defaults to the first domain.</span>
            <uui-input id="clone-primary" .value=${this._primary} placeholder="https://www.example.com"
              @input=${(e: Event) => (this._primary = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="clone-staging">Test &amp; staging domains (optional)</uui-label>
            <span slot="description">Hidden from search engines and never tracked, e.g. staging.example.com.</span>
            <uui-input id="clone-staging" .value=${this._staging} placeholder="staging.example.com"
              @input=${(e: Event) => (this._staging = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-checkbox .checked=${this._editorGroup} @change=${(e: Event) => (this._editorGroup = (e.target as HTMLInputElement).checked)}
            label="Create an editor group for this website">
            Create an editor group for this website (<em>${this._name.trim() || "…"} Editors</em>): they can edit and publish its
            pages only. Its settings and design stay with administrators.
          </uui-checkbox>
        </div>
      </uui-box>

      <uui-box headline="3. Copy">
        <p>This copies <strong>${site?.pages ?? 0} pages</strong> of <strong>${site?.name ?? ""}</strong> as a new website called
          <strong>${this._name || "…"}</strong>.</p>
        <uui-button look="primary" color="positive" label="Copy website"
          .state=${this._busy ? "waiting" : this._result?.success ? "success" : this._result ? "failed" : undefined}
          ?disabled=${this._busy || !this._name.trim() || !site} @click=${this.#clone}>Copy website</uui-button>
        ${this.#renderResult()}
      </uui-box>
    `;
  }

  #renderResult() {
    const r = this._result;
    if (!r) return nothing;
    if (!r.success) {
      return html`<div class="notice notice--error" role="alert">${r.error ?? "The website could not be copied."}</div>`;
    }
    return html`
      <div class="notice notice--success" role="status">
        <strong>Your copy is ready.</strong> ${r.pagesCopied} pages and ${r.settingsNodesCopied} settings items were copied and published.
        ${r.editorGroup ? html`The user group <strong>${r.editorGroup}</strong> was created; add users to it under Users.` : nothing}
        <div class="actions">
          <uui-button look="primary" label="Open in Content" @click=${() => this.#open(r.homeKey!)}>Open in Content</uui-button>
        </div>
        ${r.warnings.length
          ? html`<details><summary>${r.warnings.length} note(s)</summary><ul>${r.warnings.map((w) => html`<li>${w}</li>`)}</ul></details>`
          : nothing}
      </div>
    `;
  }

  static override styles = css`
    :host { display: grid; gap: var(--uui-size-layout-1); }
    .muted { color: var(--uui-color-text-alt); }
    .error { color: var(--uui-color-danger); }
    .sites { display: grid; gap: var(--uui-size-space-4); grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr)); margin-bottom: var(--uui-size-space-4); }
    .site {
      font: inherit; color: inherit; text-align: start; cursor: pointer; display: grid; gap: 2px;
      background: var(--uui-color-surface); border: 2px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius-3, 6px); padding: var(--uui-size-space-4);
    }
    .site:hover { border-color: var(--uui-color-border-emphasis); }
    .site:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .site.selected { border-color: var(--uui-color-selected); box-shadow: 0 0 0 2px var(--uui-color-selected); }
    .fields { display: grid; gap: var(--uui-size-space-4); max-width: 40rem; }
    .fields uui-input { width: 100%; }
    .notice { margin-top: var(--uui-size-space-5); padding: var(--uui-size-space-4) var(--uui-size-space-5); border-radius: var(--uui-border-radius-3, 6px); }
    .notice--success { background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent); border: 1px solid var(--uui-color-positive); }
    .notice--error { background: color-mix(in srgb, var(--uui-color-danger) 10%, transparent); border: 1px solid var(--uui-color-danger); }
    .actions { margin: var(--uui-size-space-4) 0; }
  `;
}

export default UmbfyCloneSiteElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-clone-site": UmbfyCloneSiteElement;
  }
}
