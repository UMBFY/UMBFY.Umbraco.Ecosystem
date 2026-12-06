import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchComponentIntelligenceCatalogue,
  type ComponentIntelligenceCatalogue,
  type ComponentIntelligenceEntry,
} from "../../api/content-studio-component-intelligence.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";

@customElement("umbfy-content-studio-component-explorer")
export class ContentStudioComponentExplorerElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _catalogue?: ComponentIntelligenceCatalogue;

  @state()
  private _filter = "";

  @state()
  private _kind: "all" | "documents" | "elements" = "all";

  @state()
  private _selectedKey?: string;

  #authConfig = async (): Promise<ContentStudioAuthConfig> => {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return {
      token: async () => (await auth?.getLatestToken()) ?? undefined,
    };
  };

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
  }

  async #load() {
    this._loading = true;
    this._error = undefined;
    try {
      this._catalogue = await fetchComponentIntelligenceCatalogue(() => this.#authConfig());
      if (!this._selectedKey) {
        const first = this.#entries()[0];
        this._selectedKey = first?.key;
      }
    } catch (error) {
      this._error = requestErrorKind(error);
      this._catalogue = undefined;
    } finally {
      this._loading = false;
    }
  }

  #entries(): ComponentIntelligenceEntry[] {
    if (!this._catalogue) return [];
    const docs = this._kind === "elements" ? [] : this._catalogue.documentTypes;
    const elements = this._kind === "documents" ? [] : this._catalogue.elementTypes;
    const all = [...docs, ...elements];
    const q = this._filter.trim().toLowerCase();
    if (!q) return all;
    return all.filter(
      (e) =>
        e.name.toLowerCase().includes(q) ||
        e.alias.toLowerCase().includes(q) ||
        e.purpose.displayName.toLowerCase().includes(q),
    );
  }

  #selected(): ComponentIntelligenceEntry | undefined {
    return this.#entries().find((e) => e.key === this._selectedKey) ?? this.#entries()[0];
  }

  override render() {
    if (this._loading) {
      return html`<div class="wrap" data-testid="cs-component-explorer-loading"><uui-loader></uui-loader></div>`;
    }
    if (this._error) {
      return html`
        <div class="wrap" data-testid="cs-component-explorer-error">
          <p>Could not load Component Intelligence (${this._error}).</p>
          <uui-button look="secondary" @click=${() => void this.#load()}>Retry</uui-button>
        </div>
      `;
    }
    const catalogue = this._catalogue!;
    const selected = this.#selected();
    const entries = this.#entries();

    return html`
      <div class="wrap" data-testid="cs-component-explorer">
        <header class="header">
          <div>
            <h2>Component Explorer</h2>
            <p class="tagline">
              Read-only catalogue of document and element types, purposes, fields and generation readiness.
              No AI calls and no content writes in M4.1.
            </p>
          </div>
          <div class="meta" data-testid="cs-component-explorer-fingerprint">
            <span>Fingerprint ${catalogue.schemaFingerprint.slice(0, 12)}…</span>
            <span>${catalogue.coverage.documentTypeCount} documents</span>
            <span>${catalogue.coverage.elementTypeCount} elements</span>
            <span>${catalogue.coverage.readyCount} ready</span>
          </div>
        </header>

        <div class="toolbar">
          <uui-input
            label="Filter components"
            .value=${this._filter}
            placeholder="Filter by name, alias or purpose"
            @input=${(e: Event) => {
              this._filter = (e.target as HTMLInputElement).value;
            }}
            data-testid="cs-component-explorer-filter"
          ></uui-input>
          <uui-button-group role="group" aria-label="Component kind filter">
            <uui-button
              look=${this._kind === "all" ? "primary" : "secondary"}
              aria-pressed=${this._kind === "all" ? "true" : "false"}
              @click=${() => (this._kind = "all")}
              >All</uui-button
            >
            <uui-button
              look=${this._kind === "documents" ? "primary" : "secondary"}
              aria-pressed=${this._kind === "documents" ? "true" : "false"}
              @click=${() => (this._kind = "documents")}
              >Documents</uui-button
            >
            <uui-button
              look=${this._kind === "elements" ? "primary" : "secondary"}
              aria-pressed=${this._kind === "elements" ? "true" : "false"}
              @click=${() => (this._kind = "elements")}
              >Elements</uui-button
            >
          </uui-button-group>
        </div>

        <div class="layout">
          <aside class="list" data-testid="cs-component-explorer-list">
            ${entries.length === 0
              ? html`<p class="empty">No components match this filter.</p>`
              : entries.map(
                  (entry) => html`
                    <button
                      type="button"
                      class="row ${selected?.key === entry.key ? "active" : ""}"
                      @click=${() => (this._selectedKey = entry.key)}
                      data-testid="cs-component-row"
                      data-alias=${entry.alias}
                    >
                      <strong>${entry.name}</strong>
                      <span class="muted">${entry.alias}</span>
                      <span class="pill">${entry.purpose.displayName}</span>
                      <span class="pill readiness-${entry.generationReadiness}"
                        >${entry.generationReadiness}</span
                      >
                    </button>
                  `,
                )}
          </aside>

          <section class="detail" data-testid="cs-component-explorer-detail">
            ${selected ? this.#renderDetail(selected) : html`<p class="empty">Select a component.</p>`}
          </section>
        </div>
      </div>
    `;
  }

  #renderDetail(entry: ComponentIntelligenceEntry) {
    return html`
      <h3>${entry.name}</h3>
      <p class="muted">${entry.alias} · ${entry.isElement ? "Element type" : "Document type"}</p>
      <div class="cards">
        <article>
          <h4>Purpose</h4>
          <p>
            <strong>${entry.purpose.displayName}</strong>
            <span class="muted">(${Math.round(entry.purpose.confidence * 100)}%)</span>
          </p>
          <p>${entry.purpose.explanation}</p>
        </article>
        <article>
          <h4>Generation readiness</h4>
          <p class="pill readiness-${entry.generationReadiness}">${entry.generationReadiness}</p>
          <ul>
            ${entry.readinessNotes.map((n) => html`<li>${n}</li>`)}
          </ul>
        </article>
      </div>

      <h4>Properties</h4>
      <table data-testid="cs-component-properties">
        <thead>
          <tr>
            <th>Name</th>
            <th>Editor</th>
            <th>Class</th>
            <th>Mandatory</th>
          </tr>
        </thead>
        <tbody>
          ${entry.properties.map(
            (p) => html`
              <tr>
                <td>${p.name}<div class="muted">${p.alias}</div></td>
                <td>${p.propertyEditorAlias}<div class="muted">${p.kind}</div></td>
                <td>${p.generationClass}</td>
                <td>${p.mandatory ? "Yes" : "No"}</td>
              </tr>
            `,
          )}
        </tbody>
      </table>

      ${entry.placement.length
        ? html`
            <h4>Placement restrictions</h4>
            <ul data-testid="cs-component-placement">
              ${entry.placement.map(
                (p) => html`
                  <li>
                    ${p.dataTypeName} (${p.editorKind})
                    ${p.gridColumns != null ? html`· ${p.gridColumns} columns` : nothing}
                    ${p.allowAtRoot === true ? html`· root` : nothing}
                    ${p.allowInAreas === true ? html`· may nest in areas` : nothing}
                    ${p.areaAliases.length
                      ? html`· accepted in: ${p.areaAliases.join(", ")}`
                      : nothing}
                  </li>
                `,
              )}
            </ul>
          `
        : nothing}
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }
      .wrap {
        display: flex;
        flex-direction: column;
        gap: 1rem;
        padding: 1rem 1.25rem 2rem;
      }
      .header {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: 1rem;
      }
      h2,
      h3,
      h4 {
        margin: 0 0 0.35rem;
      }
      .tagline,
      .muted {
        color: var(--uui-color-text-alt);
        margin: 0;
      }
      .meta,
      .toolbar {
        display: flex;
        flex-wrap: wrap;
        gap: 0.5rem;
        align-items: center;
      }
      .layout {
        display: grid;
        grid-template-columns: minmax(16rem, 22rem) 1fr;
        gap: 1rem;
        align-items: start;
      }
      @media (max-width: 900px) {
        .layout {
          grid-template-columns: 1fr;
        }
      }
      .list {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        max-height: 70vh;
        overflow: auto;
      }
      .row {
        display: grid;
        grid-template-columns: 1fr auto;
        gap: 0.15rem 0.5rem;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface);
        border-radius: 6px;
        padding: 0.65rem 0.75rem;
        cursor: pointer;
      }
      .row.active {
        border-color: var(--uui-color-focus);
        box-shadow: inset 0 0 0 1px var(--uui-color-focus);
      }
      .row .muted {
        grid-column: 1 / -1;
        font-size: 0.85em;
      }
      .pill {
        display: inline-block;
        padding: 0.1rem 0.45rem;
        border-radius: 999px;
        background: var(--uui-color-surface-alt);
        font-size: 0.8em;
      }
      .readiness-ready {
        background: color-mix(in srgb, var(--uui-color-positive) 20%, transparent);
      }
      .readiness-partial {
        background: color-mix(in srgb, var(--uui-color-warning) 25%, transparent);
      }
      .readiness-not-ready {
        background: color-mix(in srgb, var(--uui-color-danger) 18%, transparent);
      }
      .detail {
        border: 1px solid var(--uui-color-border);
        border-radius: 8px;
        padding: 1rem;
        background: var(--uui-color-surface);
      }
      .cards {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
        gap: 0.75rem;
        margin: 0.75rem 0 1rem;
      }
      .cards article {
        border: 1px solid var(--uui-color-border);
        border-radius: 6px;
        padding: 0.75rem;
      }
      table {
        width: 100%;
        border-collapse: collapse;
      }
      th,
      td {
        border-bottom: 1px solid var(--uui-color-border);
        padding: 0.45rem 0.35rem;
        text-align: left;
        vertical-align: top;
      }
      .empty {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-component-explorer": ContentStudioComponentExplorerElement;
  }
}
