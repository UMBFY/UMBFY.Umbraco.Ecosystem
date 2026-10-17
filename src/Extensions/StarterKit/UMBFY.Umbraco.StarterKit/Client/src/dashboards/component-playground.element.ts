import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  fetchComponentCatalog,
  fetchComponentPreviewHtml,
  type ComponentCatalogResponse,
  type ComponentEntry,
  type ComponentGroup,
} from "../api/components.api.js";

const STATUS_LABEL: Record<string, string> = {
  validated: "Validated",
  partial: "Partial",
  utility: "Utility",
  planned: "Planned",
};

/**
 * SK-NEXT-01 Component Catalog / Playground — documentation and sample preview only.
 * Independent from any Visual Editor work.
 */
@customElement("umbfy-component-playground")
export class UmbfyComponentPlaygroundElement extends UmbLitElement {
  @state() private _loadError = false;
  @state() private _catalog?: ComponentCatalogResponse;
  @state() private _group = "";
  @state() private _query = "";
  @state() private _selectedId = "";
  @state() private _variantId = "";
  @state() private _previewHtml = "";
  @state() private _previewError = "";
  @state() private _previewBusy = false;
  @state() private _previewHeight = 0;

  #getConfig?: StarterKitAuthConfigProvider;
  #previewAbort?: AbortController;
  #searchTimer?: ReturnType<typeof setTimeout>;
  #onPreviewMessage = (event: MessageEvent) => {
    const data = event.data;
    if (!data || typeof data !== "object") return;
    if ((data as { type?: string }).type !== "umbfy-playground-preview-size") return;
    const height = Number((data as { height?: unknown }).height);
    if (!Number.isFinite(height) || height <= 0) return;
    // Cap runaway heights; keep a comfortable floor so empty states do not collapse.
    this._previewHeight = Math.min(Math.max(Math.ceil(height), 320), 2400);
  };

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    window.addEventListener("message", this.#onPreviewMessage);
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("No auth context");
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      await this.#reload();
    } catch {
      this._loadError = true;
    }
  }

  override disconnectedCallback(): void {
    window.removeEventListener("message", this.#onPreviewMessage);
    super.disconnectedCallback();
  }

  get #selected(): ComponentEntry | undefined {
    return this._catalog?.items.find((i) => i.id === this._selectedId);
  }

  async #reload(): Promise<void> {
    if (!this.#getConfig) return;
    this._catalog = await fetchComponentCatalog(this.#getConfig, {
      group: this._group || undefined,
      q: this._query || undefined,
    });
    if (!this._selectedId && this._catalog.items[0]) {
      this.#select(this._catalog.items[0]);
    } else if (this._selectedId && !this._catalog.items.some((i) => i.id === this._selectedId)) {
      const first = this._catalog.items[0];
      if (first) this.#select(first);
      else {
        this._selectedId = "";
        this._previewHtml = "";
      }
    }
  }

  #onSearch(e: Event): void {
    this._query = (e.target as HTMLInputElement).value;
    clearTimeout(this.#searchTimer);
    this.#searchTimer = setTimeout(() => void this.#reload(), 200);
  }

  #setGroup(id: string): void {
    this._group = id;
    void this.#reload();
  }

  #select(entry: ComponentEntry): void {
    this._selectedId = entry.id;
    this._variantId = entry.defaultVariantId || entry.variants[0]?.id || "default";
    void this.#loadPreview();
  }

  #setVariant(id: string): void {
    this._variantId = id;
    void this.#loadPreview();
  }

  async #loadPreview(): Promise<void> {
    const entry = this.#selected;
    if (!this.#getConfig || !entry) return;
    if (!entry.registered || !entry.previewAvailable) {
      this._previewHtml = "";
      this._previewError = entry.notes || "No live sample for this entry.";
      return;
    }

    this.#previewAbort?.abort();
    this.#previewAbort = new AbortController();
    this._previewBusy = true;
    this._previewError = "";
    this._previewHeight = 0;
    try {
      this._previewHtml = await fetchComponentPreviewHtml(
        this.#getConfig,
        entry.id,
        this._variantId,
        undefined,
        this.#previewAbort.signal,
      );
    } catch {
      this._previewHtml = "";
      this._previewError = "Preview could not be loaded.";
    } finally {
      this._previewBusy = false;
    }
  }

  override render() {
    if (this._loadError) {
      return html`<div class="pg-state">
        <uui-box>
          <h2>Component Playground</h2>
          <p>The component catalogue could not be loaded. Check that you are signed in and the Starter Kit management API is available.</p>
        </uui-box>
      </div>`;
    }

    if (!this._catalog) {
      return html`<div class="pg-state"><uui-loader></uui-loader></div>`;
    }

    const selected = this.#selected;
    return html`
      <div class="pg">
        <header class="pg-head">
          <div>
            <h1>Component Playground</h1>
            <p class="pg-help">
              Searchable catalogue of Starter Kit components. Preview uses the real sample rendering pipeline —
              this is not a Visual Editor.
            </p>
          </div>
          <div class="pg-stats" aria-label="Catalogue counts">
            <span><strong>${this._catalog.registeredCount}</strong> registered</span>
            <span><strong>${this._catalog.variantCount}</strong> variants</span>
            <span><strong>${this._catalog.total}</strong> showing</span>
          </div>
        </header>

        <div class="pg-toolbar">
          <uui-input
            type="search"
            label="Search components"
            placeholder="Search name, alias, keyword…"
            .value=${this._query}
            @input=${this.#onSearch}>
          </uui-input>
          <div class="pg-groups" role="tablist" aria-label="Component groups">
            <button type="button" class="pg-chip" aria-pressed=${this._group === ""} @click=${() => this.#setGroup("")}>All</button>
            ${this._catalog.groups.map((g) => this.#groupChip(g))}
          </div>
        </div>

        <div class="pg-body">
          <aside class="pg-list" aria-label="Components">
            ${this._catalog.items.length === 0
              ? html`<p class="pg-empty">No components match this filter.</p>`
              : this._catalog.items.map((item) => html`
                  <button
                    type="button"
                    class="pg-item"
                    aria-pressed=${item.id === this._selectedId}
                    @click=${() => this.#select(item)}>
                    <span class="pg-item-name">${item.name}</span>
                    <span class="pg-item-meta">
                      <span class="pg-badge pg-badge--${item.validationStatus}">${STATUS_LABEL[item.validationStatus] ?? item.validationStatus}</span>
                      ${item.registered ? html`<span>${item.variants.length} variants</span>` : html`<span>Utility</span>`}
                    </span>
                  </button>
                `)}
          </aside>

          <section class="pg-detail" aria-live="polite">
            ${selected ? this.#detail(selected) : html`<p class="pg-empty">Select a component.</p>`}
          </section>
        </div>
      </div>
    `;
  }

  #groupChip(g: ComponentGroup) {
    return html`<button
      type="button"
      class="pg-chip"
      aria-pressed=${this._group === g.id}
      title=${g.description}
      @click=${() => this.#setGroup(g.id)}>
      ${g.name} <span class="pg-chip-count">${g.count}</span>
    </button>`;
  }

  #detail(entry: ComponentEntry) {
    return html`
      <div class="pg-detail-head">
        <h2>${entry.name}</h2>
        <p>${entry.description || "No description."}</p>
        <div class="pg-tags">
          <span class="pg-badge pg-badge--${entry.validationStatus}">${STATUS_LABEL[entry.validationStatus] ?? entry.validationStatus}</span>
          <span class="pg-tag">${entry.playgroundGroup}</span>
          ${entry.registered ? nothing : html`<span class="pg-tag">not in registry</span>`}
          ${entry.capabilities.map((c) => html`<span class="pg-tag">${c}</span>`)}
        </div>
      </div>

      <dl class="pg-meta">
        <div><dt>Id</dt><dd><code>${entry.id}</code></dd></div>
        <div><dt>Element</dt><dd><code>${entry.contentElementAlias || "—"}</code></dd></div>
        <div><dt>Settings</dt><dd><code>${entry.settingsElementAlias || "—"}</code></dd></div>
        <div><dt>Views</dt><dd><code>Umbfy/Components/${entry.viewFolder || "—"}</code></dd></div>
        <div><dt>Registry category</dt><dd>${entry.registryCategory}</dd></div>
        <div><dt>Assets</dt><dd>${entry.requiredAssetDependencies.join(", ") || "—"}</dd></div>
      </dl>

      ${entry.notes ? html`<p class="pg-notes">${entry.notes}</p>` : nothing}

      ${entry.variants.length
        ? html`<div class="pg-variants" role="group" aria-label="Variants">
            ${entry.variants.map(
              (v) => html`<button
                type="button"
                class="pg-chip"
                aria-pressed=${this._variantId === v.id}
                title=${v.description || v.name}
                @click=${() => this.#setVariant(v.id)}>${v.name}</button>`,
            )}
          </div>`
        : nothing}

      <div class="pg-preview">
        <div class="pg-preview-label">Sample preview</div>
        ${this._previewBusy
          ? html`<div class="pg-preview-frame pg-preview-frame--busy"><uui-loader></uui-loader></div>`
          : this._previewError
            ? html`<div class="pg-preview-frame pg-preview-frame--empty">${this._previewError}</div>`
            : html`<iframe
                class="pg-preview-frame"
                title="${entry.name} preview"
                sandbox="allow-scripts allow-same-origin"
                style=${this._previewHeight ? `height:${this._previewHeight}px` : nothing}
                .srcdoc=${this._previewHtml}></iframe>`}
    `;
  }

  static override styles = css`
    :host { display: block; }
    .pg { display: grid; gap: 16px; padding: 0 0 24px; }
    .pg-head { display: flex; flex-wrap: wrap; gap: 16px; justify-content: space-between; align-items: flex-start; }
    .pg-head h1 { margin: 0 0 4px; font-size: 1.35rem; }
    .pg-help { margin: 0; max-width: 42rem; color: var(--uui-color-text-alt); font-size: 0.925rem; }
    .pg-stats { display: flex; flex-wrap: wrap; gap: 12px; font-size: 0.875rem; color: var(--uui-color-text-alt); }
    .pg-stats strong { color: var(--uui-color-text); }
    .pg-toolbar { display: grid; gap: 10px; }
    uui-input { width: min(100%, 28rem); }
    .pg-groups, .pg-variants { display: flex; flex-wrap: wrap; gap: 6px; }
    .pg-chip {
      appearance: none; border: 1px solid var(--uui-color-border); background: var(--uui-color-surface);
      color: var(--uui-color-text); border-radius: 999px; padding: 0.35rem 0.75rem; font: inherit; font-size: 0.85rem; cursor: pointer;
    }
    .pg-chip[aria-pressed="true"] { background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: transparent; }
    .pg-chip-count { opacity: 0.75; margin-inline-start: 0.25rem; }
    .pg-body { display: grid; grid-template-columns: minmax(14rem, 20rem) minmax(0, 1fr); gap: 16px; align-items: start; }
    @media (max-width: 900px) { .pg-body { grid-template-columns: 1fr; } }
    .pg-list {
      display: grid; gap: 4px; max-height: min(70vh, 44rem); overflow: auto; padding: 4px;
      border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface);
    }
    .pg-item {
      appearance: none; text-align: start; border: 0; background: transparent; border-radius: 6px;
      padding: 0.65rem 0.75rem; cursor: pointer; display: grid; gap: 4px; font: inherit; color: inherit;
    }
    .pg-item:hover { background: var(--uui-color-surface-alt); }
    .pg-item[aria-pressed="true"] { background: var(--uui-color-surface-emphasis); }
    .pg-item-name { font-weight: 600; }
    .pg-item-meta { display: flex; gap: 8px; align-items: center; font-size: 0.8rem; color: var(--uui-color-text-alt); }
    .pg-detail {
      border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface);
      padding: 16px; display: grid; gap: 14px; min-height: 20rem;
    }
    .pg-detail-head h2 { margin: 0 0 4px; font-size: 1.2rem; }
    .pg-detail-head p { margin: 0; color: var(--uui-color-text-alt); }
    .pg-tags { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 8px; }
    .pg-tag, .pg-badge {
      font-size: 0.75rem; border-radius: 4px; padding: 0.15rem 0.45rem;
      background: var(--uui-color-surface-alt); border: 1px solid var(--uui-color-border);
    }
    .pg-badge--validated { background: color-mix(in srgb, var(--uui-color-positive, #2bc37c) 18%, transparent); border-color: transparent; }
    .pg-badge--utility { background: color-mix(in srgb, var(--uui-color-warning, #f5a623) 18%, transparent); border-color: transparent; }
    .pg-badge--planned { background: color-mix(in srgb, var(--uui-color-current, #3544b1) 14%, transparent); border-color: transparent; }
    .pg-meta { display: grid; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); gap: 8px 16px; margin: 0; }
    .pg-meta dt { font-size: 0.75rem; color: var(--uui-color-text-alt); }
    .pg-meta dd { margin: 0; font-size: 0.9rem; }
    .pg-meta code { font-size: 0.85rem; }
    .pg-notes { margin: 0; padding: 0.75rem 0.9rem; border-radius: 6px; background: var(--uui-color-surface-alt); font-size: 0.9rem; }
    .pg-preview-label { font-size: 0.8rem; font-weight: 600; color: var(--uui-color-text-alt); margin-bottom: 6px; }
    .pg-preview-frame {
      width: 100%; min-height: 22rem; height: min(70vh, 40rem); border: 1px solid var(--uui-color-border);
      border-radius: 8px; background: #f8fafc; display: block;
    }
    .pg-preview-frame--busy, .pg-preview-frame--empty {
      display: grid; place-items: center; color: var(--uui-color-text-alt); padding: 1.5rem; box-sizing: border-box;
    }
    .pg-empty, .pg-state { padding: 1.5rem; color: var(--uui-color-text-alt); }
  `;
}

export default UmbfyComponentPlaygroundElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-component-playground": UmbfyComponentPlaygroundElement;
  }
}
