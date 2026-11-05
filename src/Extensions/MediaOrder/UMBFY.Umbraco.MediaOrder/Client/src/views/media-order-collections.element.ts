import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  listSavedSearches,
  queryMedia,
  type MediaQueryItemDto,
  type MediaSavedSearchDto,
} from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";

type SmartCollectionId =
  | "recentlyUploaded"
  | "recentlyModified"
  | "largeFiles"
  | "favorites"
  | "exactDuplicates"
  | "missingMetadata";

const SMART_COLLECTIONS: Array<{ id: SmartCollectionId; label: string; description: string }> = [
  { id: "recentlyUploaded", label: "Recently uploaded", description: "Newest media first" },
  { id: "recentlyModified", label: "Recently modified", description: "Latest updates" },
  { id: "largeFiles", label: "Large files", description: "Above the configured size threshold" },
  { id: "favorites", label: "My favorites", description: "Your starred media" },
  { id: "exactDuplicates", label: "Exact duplicates", description: "Matching SHA-256 hashes" },
  { id: "missingMetadata", label: "Missing metadata", description: "Incomplete indexed fields" },
];

@customElement("umbfy-media-order-collections")
export class UmbfyMediaOrderCollectionsElement extends UmbLitElement {
  @state() private _selected: SmartCollectionId | "saved" = "recentlyUploaded";
  @state() private _items: MediaQueryItemDto[] = [];
  @state() private _total = 0;
  @state() private _loading = false;
  @state() private _error?: string;
  @state() private _saved: MediaSavedSearchDto[] = [];
  @state() private _selectedSavedKey?: string;

  #getAuth = createAuthConfigLoader(this);

  override connectedCallback() {
    super.connectedCallback();
    void this.#loadSaved();
    void this.#loadCollection(this._selected === "saved" ? "favorites" : this._selected);
  }

  async #loadSaved() {
    try {
      this._saved = await listSavedSearches(this.#getAuth);
    } catch {
      this._saved = [];
    }
  }

  async #loadCollection(id: SmartCollectionId) {
    this._loading = true;
    this._error = undefined;
    this._selected = id;
    try {
      const result = await queryMedia(this.#getAuth, {
        smartCollection: id,
        skip: 0,
        take: 50,
      });
      this._items = result.items ?? [];
      this._total = result.total ?? 0;
    } catch (error) {
      this._items = [];
      this._total = 0;
      this._error = error instanceof Error ? error.message : "Failed to load collection";
    } finally {
      this._loading = false;
    }
  }

  async #loadSavedSearch(search: MediaSavedSearchDto) {
    this._loading = true;
    this._error = undefined;
    this._selected = "saved";
    this._selectedSavedKey = search.searchKey;
    try {
      const definition = JSON.parse(search.definitionJson || "{}") as Record<string, unknown>;
      const result = await queryMedia(this.#getAuth, {
        ...definition,
        skip: 0,
        take: 50,
      });
      this._items = result.items ?? [];
      this._total = result.total ?? 0;
    } catch (error) {
      this._items = [];
      this._total = 0;
      this._error = error instanceof Error ? error.message : "Failed to load saved search";
    } finally {
      this._loading = false;
    }
  }

  override render() {
    return html`
      <div class="layout">
        <aside class="nav" aria-label="Smart collections">
          <h3>Smart collections</h3>
          ${SMART_COLLECTIONS.map(
            (collection) => html`
              <button
                type="button"
                class=${this._selected === collection.id ? "active" : ""}
                @click=${() => this.#loadCollection(collection.id)}
              >
                <strong>${collection.label}</strong>
                <span>${collection.description}</span>
              </button>
            `,
          )}
          ${this._saved.length
            ? html`
                <h3>Saved searches</h3>
                ${this._saved.map(
                  (search) => html`
                    <button
                      type="button"
                      class=${this._selected === "saved" && this._selectedSavedKey === search.searchKey
                        ? "active"
                        : ""}
                      @click=${() => this.#loadSavedSearch(search)}
                    >
                      <strong>${search.name}</strong>
                    </button>
                  `,
                )}
              `
            : ""}
        </aside>
        <section class="results">
          <header>
            <h2>Results</h2>
            <span>${this._total} item(s)</span>
          </header>
          ${this._loading ? html`<uui-loader></uui-loader>` : ""}
          ${this._error ? html`<div class="error">${this._error}</div>` : ""}
          ${!this._loading && !this._error && this._items.length === 0
            ? html`<div class="empty">No media matched this collection.</div>`
            : ""}
          ${this._items.length
            ? html`
                <table>
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Type</th>
                      <th>Ext</th>
                      <th>Size</th>
                      <th>Dimensions</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${this._items.map(
                      (item) => html`
                        <tr>
                          <td>${item.name}</td>
                          <td>${item.mediaTypeAlias}</td>
                          <td>${item.extension ?? "—"}</td>
                          <td>${formatMediaBytes(item.fileSizeBytes)}</td>
                          <td>
                            ${item.width && item.height ? `${item.width}×${item.height}` : "—"}
                          </td>
                        </tr>
                      `,
                    )}
                  </tbody>
                </table>
              `
            : ""}
        </section>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      padding: var(--uui-size-layout-1);
      box-sizing: border-box;
    }
    .layout {
      display: grid;
      grid-template-columns: 16rem 1fr;
      gap: var(--uui-size-layout-1);
      min-height: 100%;
    }
    .nav {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }
    .nav h3 {
      margin: var(--uui-size-space-3) 0 var(--uui-size-space-1);
      font-size: 0.85rem;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      opacity: 0.7;
    }
    .nav button {
      text-align: left;
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
      cursor: pointer;
      display: flex;
      flex-direction: column;
      gap: 0.15rem;
    }
    .nav button.active {
      border-color: var(--uui-color-selected);
      background: var(--uui-color-surface-emphasis);
    }
    .nav button span {
      font-size: 0.8rem;
      opacity: 0.75;
    }
    .results header {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      margin-bottom: var(--uui-size-space-4);
    }
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: left;
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border-bottom: 1px solid var(--uui-color-border);
    }
    .empty,
    .error {
      padding: var(--uui-size-space-5);
      border: 1px dashed var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyMediaOrderCollectionsElement;
export { UmbfyMediaOrderCollectionsElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-collections": UmbfyMediaOrderCollectionsElement;
  }
}
