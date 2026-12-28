import {
  css,
  html,
  nothing,
  customElement,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  assignSiteTheme,
  fetchThemeGallery,
  type ThemeGallery,
  type ThemeGalleryTheme,
} from "../api/theme-gallery.api.js";

/**
 * Designs hub: gallery of Theme nodes under a Designs folder (colour strips, site theme, how-to).
 */
@customElement("umbfy-sk-designs-gallery")
export class UmbfySkDesignsGalleryElement extends UmbLitElement {
  @state() private _gallery?: ThemeGallery;
  @state() private _filter = "";
  @state() private _error?: string;
  @state() private _busy?: string;
  @state() private _showDevNote = false;

  #folderKey?: string;
  #getConfig?: StarterKitAuthConfigProvider;
  #abort?: AbortController;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      this.#folderKey = workspace?.getUnique() ?? undefined;
      void this.#load();
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    if (!this.#getConfig || !this.#folderKey) return;
    this.#abort?.abort();
    this.#abort = new AbortController();
    try {
      this._gallery = await fetchThemeGallery(this.#getConfig, this.#folderKey, this.#abort.signal);
      this._error = undefined;
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._error = serverErrorMessage(error) ?? "Themes could not be loaded.";
    }
  }

  get #filtered(): ThemeGalleryTheme[] {
    const q = this._filter.trim().toLocaleLowerCase();
    const themes = this._gallery?.themes ?? [];
    if (!q) return themes;
    return themes.filter((t) => t.name.toLocaleLowerCase().includes(q));
  }

  #openTheme(theme: ThemeGalleryTheme): void {
    globalThis.location.assign(`/umbraco/section/content/workspace/document/edit/${theme.key}`);
  }

  #createTheme(): void {
    if (!this.#folderKey || !this._gallery?.themeDocumentTypeKey) return;
    globalThis.location.assign(
      `/umbraco/section/content/workspace/document/create/parent/document/${this.#folderKey}/${this._gallery.themeDocumentTypeKey}`,
    );
  }

  async #useOnSite(theme: ThemeGalleryTheme): Promise<void> {
    if (!this.#getConfig || !this.#folderKey || !this._gallery?.canAssign) return;
    this._busy = theme.key;
    try {
      await assignSiteTheme(this.#getConfig, this.#folderKey, theme.key);
      await this.#load();
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "Could not set the site theme.";
    } finally {
      this._busy = undefined;
    }
  }

  override render() {
    return html`
      <div class="dg">
        <header class="dg-head">
          <div>
            <h2>Themes</h2>
            <p class="dg-help">Create a look, edit colours and fonts, then set it as this site's theme.</p>
          </div>
          <button type="button" class="dg-primary" @click=${() => this.#createTheme()}>Create Theme</button>
        </header>

        <div class="dg-how">
          <ol>
            <li>Create or open a theme</li>
            <li>Edit brand colours and fonts in Theme Designer</li>
            <li>Save and publish the theme</li>
            <li>Choose <strong>Use as site theme</strong> below (or Settings › Design)</li>
          </ol>
          <button type="button" class="dg-link" @click=${() => { this._showDevNote = !this._showDevNote; }}>
            ${this._showDevNote ? "Hide developer note" : "Developer note"}
          </button>
          ${this._showDevNote
            ? html`<p class="dg-help">Published themes compile CSS under <code>/assets/umbfy/</code>. Editors do not need those paths.</p>`
            : nothing}
        </div>

        <label class="dg-filter">
          <span class="dg-visually-hidden">Filter themes</span>
          <input type="search" placeholder="Type to filter…"
            .value=${this._filter}
            @input=${(e: Event) => { this._filter = (e.target as HTMLInputElement).value; }} />
        </label>

        ${this._error ? html`<p class="dg-error" role="alert">${this._error}</p>` : nothing}

        ${!this._gallery
          ? html`<p class="dg-help">Loading themes…</p>`
          : this.#filtered.length === 0
            ? html`<p class="dg-empty" role="status">${this._filter
                ? "No themes match that filter."
                : "No themes yet. Create Theme to start from a preset look."}</p>`
            : html`<ul class="dg-grid" role="list">
                ${this.#filtered.map((theme) => this.#card(theme))}
              </ul>`}
      </div>
    `;
  }

  #card(theme: ThemeGalleryTheme) {
    const status = theme.published
      ? (theme.hasDraft ? "Published · edits pending" : "Published")
      : "Draft";
    return html`<li class="dg-card" role="listitem">
      <div class="dg-card-main">
        <div class="dg-card-title">
          <strong>${theme.name}</strong>
          ${theme.isSiteTheme ? html`<span class="dg-badge">Site theme</span>` : nothing}
        </div>
        <span class="dg-status">${status}</span>
        <div class="dg-actions">
          <button type="button" class="dg-secondary" @click=${() => this.#openTheme(theme)}>Open</button>
          ${this._gallery?.canAssign && !theme.isSiteTheme
            ? html`<button type="button" class="dg-secondary" ?disabled=${this._busy === theme.key}
                @click=${() => void this.#useOnSite(theme)}>
                ${this._busy === theme.key ? "Setting…" : "Use as site theme"}
              </button>`
            : nothing}
        </div>
      </div>
      <div class="dg-strip" aria-hidden="true">
        ${theme.colours.slice(0, 3).map((c) => html`<span style="background:${c}"></span>`)}
      </div>
    </li>`;
  }

  static override styles = css`
    :host { display: block; padding: var(--uui-size-layout-1, 20px); font-family: var(--uui-font-family), sans-serif; color: var(--uui-color-text); }
    .dg { display: grid; gap: 18px; max-width: 960px; }
    .dg-head { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 12px; }
    h2 { margin: 0 0 4px; font-size: 22px; }
    .dg-help { margin: 0; color: var(--uui-color-text-alt); font-size: 13px; line-height: 1.5; }
    .dg-how { padding: 14px 16px; border: 1px solid var(--uui-color-border); border-radius: 12px; background: var(--uui-color-surface-alt); display: grid; gap: 8px; }
    .dg-how ol { margin: 0; padding-left: 1.2rem; font-size: 13.5px; line-height: 1.55; }
    .dg-filter input { width: 100%; max-width: 320px; box-sizing: border-box; font: inherit; padding: 8px 10px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); color: inherit; }
    .dg-grid { list-style: none; margin: 0; padding: 0; display: grid; gap: 12px; }
    .dg-card { display: grid; grid-template-columns: 1fr auto; gap: 12px; align-items: stretch; padding: 14px 16px; border: 1px solid var(--uui-color-border); border-radius: 12px; background: var(--uui-color-surface); }
    .dg-card-main { display: grid; gap: 8px; min-width: 0; }
    .dg-card-title { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .dg-badge { font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: .04em; padding: 2px 8px; border-radius: 999px; background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); }
    .dg-status { font-size: 12.5px; color: var(--uui-color-text-alt); }
    .dg-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .dg-strip { display: flex; flex-direction: column; width: 18px; border-radius: 8px; overflow: hidden; border: 1px solid rgba(0,0,0,.08); }
    .dg-strip span { flex: 1; min-height: 22px; }
    .dg-primary, .dg-secondary { font: inherit; cursor: pointer; border-radius: 8px; padding: 8px 14px; }
    .dg-primary { border: 0; background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); font-weight: 600; }
    .dg-secondary { border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); color: inherit; }
    .dg-secondary:disabled { opacity: .55; cursor: default; }
    .dg-link { background: none; border: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; padding: 0; font: inherit; font-size: 12.5px; justify-self: start; }
    .dg-error { color: var(--uui-color-danger); margin: 0; }
    .dg-empty { margin: 0; color: var(--uui-color-text-alt); }
    .dg-visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    code { font-size: 12px; }
  `;
}

export default UmbfySkDesignsGalleryElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-designs-gallery": UmbfySkDesignsGalleryElement;
  }
}
