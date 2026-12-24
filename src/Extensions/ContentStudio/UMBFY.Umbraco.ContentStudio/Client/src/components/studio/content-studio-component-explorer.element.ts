import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  acceptanceLabel,
  fetchComponentIntelligenceCatalogue,
  fetchScopedComponentIntelligence,
  purposeMatchLabel,
  readinessLabel,
  type ComponentIntelligenceCatalogue,
  type ComponentIntelligenceEntry,
  type ScopedComponentIntelligenceCatalogue,
} from "../../api/content-studio-component-intelligence.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import { DestinationRequestGate } from "./studio-destination.shared.js";
import { contentStudioSelectStyles } from "../../ui/select.js";

@customElement("umbfy-content-studio-component-explorer")
export class ContentStudioComponentExplorerElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _catalogue?: ComponentIntelligenceCatalogue;

  @state()
  private _scoped?: ScopedComponentIntelligenceCatalogue;

  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _filter = "";

  @state()
  private _kind: "all" | "documents" | "elements" = "all";

  @state()
  private _selectedKey?: string;

  @state()
  private _documentTypeKey = "";

  @state()
  private _propertyTypeKey = "";

  @state()
  private _mode: "scoped" | "schema" = "scoped";

  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();
  #loadKey = "";

  #authConfig = async (): Promise<ContentStudioAuthConfig> => {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return {
      token: async () => (await auth?.getLatestToken()) ?? undefined,
    };
  };

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading) return;
        const key = `${snapshot.generation}|${snapshot.selectedSiteRootKey ?? ""}|${snapshot.selectedCulture ?? ""}|${this._mode}|${this._documentTypeKey}|${this._propertyTypeKey}`;
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        void this.#load();
      });
    });
  }

  override connectedCallback() {
    super.connectedCallback();
    if (!this.#studio) void this.#load();
  }

  async #load() {
    const studio = this.#studio;
    const snap = this._snapshot ?? studio?.getSnapshot();
    const req = this.#gate.begin(studio?.createScopeSignal());
    this._loading = true;
    this._error = undefined;

    try {
      if (this._mode === "schema" || !snap?.selectedSiteRootKey) {
        const catalogue = await fetchComponentIntelligenceCatalogue(
          () => this.#authConfig(),
          req.signal,
        );
        if (!req.isCurrent()) return;
        this._catalogue = catalogue;
        this._scoped = undefined;
        this.#resetInvalidSelections(catalogue);
        if (!this._selectedKey) {
          const first = this.#entriesFromCatalogue(catalogue)[0];
          this._selectedKey = first?.key;
        }
        if (!this._documentTypeKey && catalogue.documentTypes[0]) {
          this._documentTypeKey = catalogue.documentTypes[0].key;
        }
      } else {
        // Schema catalogue drives document/property pickers; refresh when fingerprint drifts.
        let catalogue = this._catalogue;
        if (!catalogue) {
          catalogue = await fetchComponentIntelligenceCatalogue(
            () => this.#authConfig(),
            req.signal,
          );
          if (!req.isCurrent()) return;
          this._catalogue = catalogue;
        }

        // Default document type before the scoped fetch so initial load is not empty.
        let documentTypeKey = this._documentTypeKey;
        if (!documentTypeKey && catalogue.documentTypes[0]) {
          documentTypeKey = catalogue.documentTypes[0].key;
          this._documentTypeKey = documentTypeKey;
        }
        this.#resetInvalidSelections(catalogue);
        documentTypeKey = this._documentTypeKey;
        if (this._propertyTypeKey && !this.#compositionProperties().some((p) => p.key === this._propertyTypeKey)) {
          this._propertyTypeKey = "";
        }

        let scoped = await fetchScopedComponentIntelligence(
          {
            siteRootKey: snap.selectedSiteRootKey,
            culture: snap.selectedCulture || undefined,
            targetDocumentTypeKey: documentTypeKey || undefined,
            targetPropertyTypeKey: this._propertyTypeKey || undefined,
          },
          () => this.#authConfig(),
          req.signal,
        );
        if (!req.isCurrent()) return;

        // Scoped mode never falls back to global component lists.
        this._scoped = scoped;
        if (
          catalogue.schemaFingerprint &&
          scoped.schemaFingerprint &&
          catalogue.schemaFingerprint !== scoped.schemaFingerprint
        ) {
          const refreshed = await fetchComponentIntelligenceCatalogue(
            () => this.#authConfig(),
            req.signal,
          );
          if (!req.isCurrent()) return;
          this._catalogue = refreshed;
          this.#resetInvalidSelections(refreshed);
          documentTypeKey = this._documentTypeKey;
          // Selections may change after refresh — reload scoped against current picks.
          const refreshedScoped = await fetchScopedComponentIntelligence(
            {
              siteRootKey: snap.selectedSiteRootKey,
              culture: snap.selectedCulture || undefined,
              targetDocumentTypeKey: documentTypeKey || undefined,
              targetPropertyTypeKey: this._propertyTypeKey || undefined,
            },
            () => this.#authConfig(),
            req.signal,
          );
          if (!req.isCurrent()) return;
          this._scoped = refreshedScoped;
          scoped = refreshedScoped;
        }

        if (!this._selectedKey || !scoped.allowedComponents.some((c) => c.key === this._selectedKey)) {
          this._selectedKey = scoped.allowedComponents[0]?.key;
        }
      }
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      if (this._mode === "schema") this._catalogue = undefined;
      else this._scoped = undefined;
    } finally {
      if (req.isCurrent()) this._loading = false;
    }
  }

  #resetInvalidSelections(catalogue: ComponentIntelligenceCatalogue) {
    if (this._documentTypeKey && !catalogue.documentTypes.some((d) => d.key === this._documentTypeKey)) {
      this._documentTypeKey = catalogue.documentTypes[0]?.key ?? "";
      this._propertyTypeKey = "";
      this._selectedKey = undefined;
    }
    if (this._propertyTypeKey) {
      const props = this.#compositionProperties();
      if (!props.some((p) => p.key === this._propertyTypeKey)) {
        this._propertyTypeKey = "";
      }
    }
  }

  #entriesFromCatalogue(catalogue: ComponentIntelligenceCatalogue): ComponentIntelligenceEntry[] {
    const docs = this._kind === "elements" ? [] : catalogue.documentTypes;
    const elements = this._kind === "documents" ? [] : catalogue.elementTypes;
    return [...docs, ...elements];
  }

  #entries(): ComponentIntelligenceEntry[] {
    // Scoped mode must never present global catalogue rows as composition capabilities.
    if (this._mode === "scoped") {
      return this._scoped ? this.#filterEntries(this._scoped.allowedComponents) : [];
    }
    if (!this._catalogue) return [];
    return this.#filterEntries(this.#entriesFromCatalogue(this._catalogue));
  }

  #filterEntries(all: ComponentIntelligenceEntry[]): ComponentIntelligenceEntry[] {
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

  #compositionProperties() {
    const doc = this._catalogue?.documentTypes.find((d) => d.key === this._documentTypeKey);
    return (doc?.properties ?? []).filter((p) => p.kind === "blockGrid" || p.kind === "blockList");
  }

  #onDocumentTypeChange(e: Event) {
    this._documentTypeKey = (e.target as HTMLSelectElement).value;
    this._propertyTypeKey = "";
    this._selectedKey = undefined;
    this.#loadKey = "";
    void this.#load();
  }

  #onPropertyChange(e: Event) {
    this._propertyTypeKey = (e.target as HTMLSelectElement).value;
    this._selectedKey = undefined;
    this.#loadKey = "";
    void this.#load();
  }

  #onModeChange(mode: "scoped" | "schema") {
    this._mode = mode;
    this._selectedKey = undefined;
    this.#loadKey = "";
    void this.#load();
  }

  override render() {
    if (this._loading) {
      return html`<div class="wrap" data-testid="cs-component-explorer-loading" aria-busy="true" aria-live="polite">
        <uui-loader></uui-loader>
        <p class="muted">Loading Component Intelligence…</p>
      </div>`;
    }
    if (this._error) {
      const label =
        this._error === "forbidden"
          ? "Forbidden — you need Browse permission on the selected website and access to the current language."
          : this._error === "unauthorized"
            ? "Unauthorized — sign in again to continue."
            : `Could not load Component Intelligence (${this._error}).`;
      return html`
        <div class="wrap" data-testid="cs-component-explorer-error" role="alert">
          <p>${label}</p>
          <uui-button look="secondary" @click=${() => void this.#load()}>Retry</uui-button>
        </div>
      `;
    }

    const snap = this._snapshot;
    const entries = this.#entries();
    const selected = this.#selected();
    const fingerprint =
      this._mode === "scoped" ? this._scoped?.schemaFingerprint : this._catalogue?.schemaFingerprint;
    const coverage = this._mode === "scoped" ? this._scoped?.coverage : this._catalogue?.coverage;
    const compositionProperties = this.#compositionProperties();

    return html`
      <div class="wrap" data-testid="cs-component-explorer">
        <header class="header">
          <div>
            <h2>Component Explorer</h2>
            <p class="tagline">
              Read-only catalogue of document and element types, purposes, fields and generation readiness.
            </p>
          </div>
          <div class="meta" data-testid="cs-component-explorer-fingerprint">
            <span>Fingerprint ${(fingerprint ?? "").slice(0, 12)}…</span>
            <span>${coverage?.documentTypeCount ?? 0} documents</span>
            <span>${coverage?.elementTypeCount ?? 0} elements</span>
            <span>${coverage?.readyCount ?? 0} ready</span>
          </div>
        </header>

        <div class="toolbar" data-testid="cs-component-explorer-scope">
          <uui-button-group role="group" aria-label="Catalogue scope">
            <uui-button
              look=${this._mode === "scoped" ? "primary" : "secondary"}
              aria-pressed=${this._mode === "scoped" ? "true" : "false"}
              @click=${() => this.#onModeChange("scoped")}
              data-testid="cs-component-explorer-mode-scoped"
              >Scoped composition</uui-button
            >
            <uui-button
              look=${this._mode === "schema" ? "primary" : "secondary"}
              aria-pressed=${this._mode === "schema" ? "true" : "false"}
              @click=${() => this.#onModeChange("schema")}
              data-testid="cs-component-explorer-mode-schema"
              >Installation schema</uui-button
            >
          </uui-button-group>

          ${this._mode === "scoped"
            ? html`
                <span class="muted" data-testid="cs-component-explorer-site">
                  Website ${snap?.selectedSiteRootKey ? snap.selectedSiteRootKey.slice(0, 8) + "…" : "(select in Studio toolbar)"}
                  · Culture ${snap?.selectedCulture || "(all / invariant)"}
                </span>
                <label class="field">
                  <span>Document type</span>
                  <select
                    data-testid="cs-component-explorer-doctype"
                    @change=${this.#onDocumentTypeChange}
                  >
                    <option value="" .selected=${!this._documentTypeKey}>Select document type</option>
                    ${(this._catalogue?.documentTypes ?? []).map(
                      (d) => html`<option
                        value=${d.key}
                        .selected=${d.key === this._documentTypeKey}
                      >${d.name} (${d.alias})</option>`,
                    )}
                  </select>
                </label>
                <label class="field">
                  <span>Block Grid / List property</span>
                  <select
                    data-testid="cs-component-explorer-property"
                    @change=${this.#onPropertyChange}
                    ?disabled=${compositionProperties.length === 0}
                  >
                    <option value="" .selected=${!this._propertyTypeKey}>All composition properties</option>
                    ${compositionProperties.map(
                      (p) => html`<option
                        value=${p.key}
                        .selected=${p.key === this._propertyTypeKey}
                      >${p.name} (${p.alias})</option>`,
                    )}
                  </select>
                </label>
              `
            : html`<span class="muted">Installation-wide schema catalogue (not permission-scoped).</span>`}
        </div>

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
          ${this._mode === "schema"
            ? html`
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
              `
            : nothing}
        </div>

        ${this._mode === "scoped" && !snap?.selectedSiteRootKey
          ? html`<p class="empty" data-testid="cs-component-explorer-empty-site" role="status">
              Select a website in the Studio toolbar to load scoped composition capabilities.
            </p>`
          : this._mode === "scoped" && !this._documentTypeKey
            ? html`<p class="empty" data-testid="cs-component-explorer-empty-doctype" role="status">
                Choose a document type to see property-specific allowed components.
              </p>`
            : html`
                <div class="layout">
                  <aside class="list" data-testid="cs-component-explorer-list">
                    ${entries.length === 0
                      ? html`<p class="empty" data-testid="cs-component-explorer-empty">No components match this scope.</p>`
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
                              <span class="pill">${purposeMatchLabel(entry.purpose.matchStrength)}</span>
                              <span class="pill readiness-${entry.generationReadiness}"
                                >${readinessLabel(entry.generationReadiness)}</span
                              >
                            </button>
                          `,
                        )}
                  </aside>

                  <section class="detail" data-testid="cs-component-explorer-detail">
                    ${selected
                      ? this.#renderDetail(selected)
                      : html`<p class="empty">Select a component.</p>`}
                  </section>
                </div>
              `}
      </div>
    `;
  }

  #renderDetail(entry: ComponentIntelligenceEntry) {
    const readiness = entry.readiness;
    return html`
      <h3>${entry.name}</h3>
      <p class="muted">${entry.alias} · ${entry.isElement ? "Element type" : "Document type"}</p>
      <div class="cards">
        <article>
          <h4>Purpose</h4>
          <p>
            <strong>${entry.purpose.displayName}</strong>
            <span class="pill">${purposeMatchLabel(entry.purpose.matchStrength)}</span>
          </p>
          <p>${entry.purpose.explanation}</p>
          ${entry.purpose.alternatePurposeIds?.length
            ? html`<p class="muted">Alternatives: ${entry.purpose.alternatePurposeIds.join(", ")}</p>`
            : nothing}
          ${entry.purpose.evidence?.length
            ? html`<ul>
                ${entry.purpose.evidence.map((e) => html`<li>${e}</li>`)}
              </ul>`
            : nothing}
        </article>
        <article>
          <h4>Generation readiness</h4>
          <p class="pill readiness-${entry.generationReadiness}">${readinessLabel(entry.generationReadiness)}</p>
          <ul data-testid="cs-component-readiness-dimensions">
            <li>Text: ${readinessLabel(readiness?.textGeneration)}</li>
            <li>Mandatory: ${readinessLabel(readiness?.mandatoryProperties)}</li>
            <li>Settings: ${readinessLabel(readiness?.settings)}</li>
            <li>References: ${readinessLabel(readiness?.references)}</li>
            <li>Nested: ${readinessLabel(readiness?.nestedComposition)}</li>
            <li>Validation: ${readinessLabel(readiness?.validationConstraints)}</li>
            <li>Placement: ${readinessLabel(readiness?.placementCompatibility)}</li>
          </ul>
          <ul>
            ${(readiness?.reasons ?? entry.readinessNotes).map((n) => html`<li>${n}</li>`)}
          </ul>
          ${readiness?.requiredEditorActions?.length
            ? html`
                <h5>Required editor actions</h5>
                <ul data-testid="cs-component-editor-actions">
                  ${readiness.requiredEditorActions.map((a) => html`<li>${a}</li>`)}
                </ul>
              `
            : nothing}
        </article>
      </div>

      <h4>Properties</h4>
      <table data-testid="cs-component-properties">
        <thead>
          <tr>
            <th>Name</th>
            <th>Editor / Data Type</th>
            <th>Class</th>
            <th>Mandatory</th>
            <th>Variations</th>
          </tr>
        </thead>
        <tbody>
          ${entry.properties.map(
            (p) => html`
              <tr>
                <td>${p.name}<div class="muted">${p.alias}</div></td>
                <td>
                  ${p.propertyEditorAlias}
                  <div class="muted">${p.kind}</div>
                  <div class="muted">DataType ${p.dataTypeKey?.slice(0, 8)}…</div>
                </td>
                <td>${p.generationClass}</td>
                <td>${p.mandatory ? "Yes" : "No"}</td>
                <td>${p.variations || "—"}</td>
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
                  <li data-testid="cs-component-placement-registration">
                    ${p.dataTypeName} (${p.editorKind})
                    ${p.readiness
                      ? html`<span class="pill readiness-${p.readiness.overall}"
                          >${readinessLabel(p.readiness.overall)}</span
                        >`
                      : nothing}
                    ${p.gridColumns != null ? html`· ${p.gridColumns} columns` : nothing}
                    ${p.allowAtRoot === true ? html`· root` : nothing}
                    ${p.allowInAreas === true ? html`· may nest in areas` : nothing}
                    ${p.acceptedAreas?.length
                      ? html`
                          <ul>
                            ${p.acceptedAreas.map(
                              (a) => html`
                                <li>
                                  Area ${a.areaAlias || a.areaKey.slice(0, 8)}
                                  (${acceptanceLabel(a.acceptance)})
                                  · parent ${a.parentBlockContentTypeAlias || a.parentBlockContentTypeKey.slice(0, 8)}
                                </li>
                              `,
                            )}
                          </ul>
                        `
                      : nothing}
                  </li>
                `,
              )}
            </ul>
          `
        : nothing}

      ${entry.dependencies?.length
        ? html`
            <h4>Nested dependencies</h4>
            <ul data-testid="cs-component-dependencies">
              ${entry.dependencies.map(
                (d) => html`
                  <li>
                    ${d.name} (${d.alias}) · ${d.relationKind} · depth ${d.depth}
                    ${d.cycleDetected ? html`· cycle` : nothing}
                    ${d.truncated ? html`· truncated` : nothing}
                  </li>
                `,
              )}
            </ul>
          `
        : nothing}
    `;
  }

  static override styles = [
    contentStudioSelectStyles,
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
      h4,
      h5 {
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
      .field {
        display: flex;
        flex-direction: column;
        gap: 0.2rem;
        font-size: 0.85em;
      }
      .field select {
        min-width: 14rem;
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
