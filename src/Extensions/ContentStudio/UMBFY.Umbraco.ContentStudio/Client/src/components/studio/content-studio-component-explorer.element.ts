import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import {
  acceptanceLabel,
  fetchComponentIntelligenceCatalogue,
  fetchScopedComponentIntelligence,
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
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import "../content-studio-block-settings.element.js";

const READINESS: Record<string, { term: string; color: "positive" | "warning" | "danger" | "default" }> = {
  ready: { term: "contentStudio_blocksReady", color: "positive" },
  partial: { term: "contentStudio_blocksPartial", color: "warning" },
  "not-ready": { term: "contentStudio_blocksNotReady", color: "danger" },
  "not-applicable": { term: "contentStudio_blocksNotApplicable", color: "default" },
};

const FILLED_BY: Record<string, string> = {
  ai: "contentStudio_blocksFilledByAi",
  choice: "contentStudio_blocksFilledByChoice",
  default: "contentStudio_blocksFilledBySetting",
  you: "contentStudio_blocksFilledByYou",
  never: "contentStudio_blockUseNever",
};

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

  /** Block settings count for every website, so they need access to Settings. */
  @state()
  private _maySet = false;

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
    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (user) => {
      this.observe(user?.allowedSections, (sections) => (this._maySet = !!sections?.includes("Umb.Section.Settings")));
    });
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

  /** Shows the saved block at once. Only the place it can take on this page stays as it was read for this page. */
  #onSettingsChanged(saved: ComponentIntelligenceEntry) {
    const update = (e: ComponentIntelligenceEntry): ComponentIntelligenceEntry =>
      e.key === saved.key
        ? {
            ...e,
            purpose: saved.purpose,
            purposeSetBy: saved.purposeSetBy,
            aiMayUse: saved.aiMayUse,
            settingsRevision: saved.settingsRevision,
            properties: saved.properties,
          }
        : e;
    if (this._catalogue) this._catalogue = { ...this._catalogue, elementTypes: this._catalogue.elementTypes.map(update) };
    if (this._scoped) this._scoped = { ...this._scoped, allowedComponents: this._scoped.allowedComponents.map(update) };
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

  #readiness(status: string | undefined) {
    const known = READINESS[status ?? ""];
    return html`<uui-tag look="secondary" color=${known?.color ?? "default"}
      >${this.localize.term(known?.term ?? "contentStudio_statusUnknown")}</uui-tag
    >`;
  }

  #state(entry: ComponentIntelligenceEntry) {
    return entry.aiMayUse === false
      ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_blocksSwitchedOff")}</uui-tag>`
      : this.#readiness(entry.generationReadiness);
  }

  override render() {
    const header = pageHeader(
      this.localize.term("contentStudio_blocksTitle"),
      this.localize.term("contentStudio_blocksIntro"),
    );
    if (this._loading) {
      return html`<div class="page" data-testid="cs-component-explorer-loading" aria-busy="true" aria-live="polite">
        ${header}<uui-loader></uui-loader>
      </div>`;
    }
    if (this._error) {
      const term =
        this._error === "forbidden"
          ? "contentStudio_blocksForbidden"
          : this._error === "unauthorized"
            ? "contentStudio_statusUnauthorized"
            : "contentStudio_statusFailed";
      return html`
        <div class="page" data-testid="cs-component-explorer-error" role="alert">
          ${header}
          <uui-box>
            <p>${this.localize.term(term)}</p>
            <uui-button look="secondary" @click=${() => void this.#load()}>${this.localize.term("contentStudio_statusRetry")}</uui-button>
          </uui-box>
        </div>
      `;
    }

    const scoped = this._mode === "scoped";
    return html`
      <div class="page" data-testid="cs-component-explorer">
        ${header}

        <uui-button-group
          role="group"
          aria-label=${this.localize.term("contentStudio_blocksShow")}
          data-testid="cs-component-explorer-scope"
        >
          <uui-button
            look=${scoped ? "primary" : "secondary"}
            aria-pressed=${scoped ? "true" : "false"}
            @click=${() => this.#onModeChange("scoped")}
            data-testid="cs-component-explorer-mode-scoped"
            >${this.localize.term("contentStudio_blocksForPageType")}</uui-button
          >
          <uui-button
            look=${scoped ? "secondary" : "primary"}
            aria-pressed=${scoped ? "false" : "true"}
            @click=${() => this.#onModeChange("schema")}
            data-testid="cs-component-explorer-mode-schema"
            >${this.localize.term("contentStudio_blocksEverything")}</uui-button
          >
        </uui-button-group>

        <div class="filters">${scoped ? this.#renderPageTypePicker() : this.#renderKindPicker()}
          <uui-input
            label=${this.localize.term("contentStudio_blocksSearch")}
            .value=${this._filter}
            placeholder=${this.localize.term("contentStudio_blocksSearch")}
            @input=${(e: Event) => {
              this._filter = (e.target as HTMLInputElement).value;
            }}
            data-testid="cs-component-explorer-filter"
          ></uui-input>
        </div>

        ${scoped && !this._snapshot?.selectedSiteRootKey
          ? html`<p class="empty" data-testid="cs-component-explorer-empty-site" role="status">${this.localize.term("contentStudio_blocksNeedsWebsite")}</p>`
          : scoped && !this._documentTypeKey
            ? html`<p class="empty" data-testid="cs-component-explorer-empty-doctype" role="status">
                ${this.localize.term("contentStudio_blocksNeedsPageType")}
              </p>`
            : this.#renderEntries()}
      </div>
    `;
  }

  #renderPageTypePicker() {
    const properties = this.#compositionProperties();
    return html`
      <label>
        <span>${this.localize.term("contentStudio_pageComposerDocumentType")}</span>
        <select data-testid="cs-component-explorer-doctype" @change=${this.#onDocumentTypeChange}>
          <option value="" .selected=${!this._documentTypeKey}>${this.localize.term("contentStudio_blocksChoosePageType")}</option>
          ${(this._catalogue?.documentTypes ?? []).map(
            (d) => html`<option value=${d.key} .selected=${d.key === this._documentTypeKey}>${d.name}</option>`,
          )}
        </select>
      </label>
      ${properties.length
        ? html`<label>
            <span>${this.localize.term("contentStudio_pageComposerProperty")}</span>
            <select data-testid="cs-component-explorer-property" @change=${this.#onPropertyChange}>
              <option value="" .selected=${!this._propertyTypeKey}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${properties.map(
                (p) => html`<option value=${p.key} .selected=${p.key === this._propertyTypeKey}>${p.name}</option>`,
              )}
            </select>
          </label>`
        : nothing}
    `;
  }

  #renderKindPicker() {
    return html`<label>
      <span>${this.localize.term("contentStudio_blocksShow")}</span>
      <select
        @change=${(e: Event) => {
          this._kind = (e.target as HTMLSelectElement).value as typeof this._kind;
        }}
      >
        <option value="all" .selected=${this._kind === "all"}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
        <option value="elements" .selected=${this._kind === "elements"}>${this.localize.term("contentStudio_blocksKindBlocks")}</option>
        <option value="documents" .selected=${this._kind === "documents"}>${this.localize.term("contentStudio_blocksKindPages")}</option>
      </select>
    </label>`;
  }

  #renderEntries() {
    const entries = this.#entries();
    const selected = this.#selected();
    const count = (readiness: string) => String(entries.filter((e) => e.generationReadiness === readiness).length);
    return html`
      <p class="muted" role="status">
        ${this.localize.term("contentStudio_blocksSummary", String(entries.length), count("ready"), count("partial"))}
      </p>
      <div class="layout">
        <div class="list" data-testid="cs-component-explorer-list">
          ${entries.length === 0
            ? html`<p class="empty" data-testid="cs-component-explorer-empty">${this.localize.term("contentStudio_blocksEmpty")}</p>`
            : entries.map(
                (entry) => html`
                  <button
                    type="button"
                    class="row ${selected?.key === entry.key ? "active" : ""}"
                    aria-pressed=${selected?.key === entry.key ? "true" : "false"}
                    @click=${() => (this._selectedKey = entry.key)}
                    data-testid="cs-component-row"
                    data-alias=${entry.alias}
                  >
                    <strong>${entry.name}</strong>
                    ${this.#state(entry)}
                  </button>
                `,
              )}
        </div>
        <uui-box data-testid="cs-component-explorer-detail">
          ${selected ? this.#renderDetail(selected) : html`<p class="empty">${this.localize.term("contentStudio_blocksChoose")}</p>`}
        </uui-box>
      </div>
    `;
  }

  #renderDetail(entry: ComponentIntelligenceEntry) {
    const settings = entry.isElement && this._maySet;
    const readiness = entry.readiness;
    const actions = readiness?.requiredEditorActions ?? [];
    const notes = readiness?.reasons ?? entry.readinessNotes;
    const checks: Array<[string, string | undefined]> = [
      ["contentStudio_blocksCheckText", readiness?.textGeneration],
      ["contentStudio_blocksCheckRequired", readiness?.mandatoryProperties],
      ["contentStudio_blocksCheckSettings", readiness?.settings],
      ["contentStudio_blocksCheckLinks", readiness?.references],
      ["contentStudio_blocksCheckNested", readiness?.nestedComposition],
      ["contentStudio_blocksCheckRules", readiness?.validationConstraints],
      ["contentStudio_blocksCheckPlacement", readiness?.placementCompatibility],
    ];
    return html`
      <div class="title">
        <h2>${entry.name}</h2>
        ${this.#state(entry)}
      </div>
      ${entry.aiMayUse === false ? html`<p>${this.localize.term("contentStudio_blocksSwitchedOffHint")}</p>` : nothing}
      ${settings ? nothing : html`<p>${this.localize.term("contentStudio_blocksGoodFor", entry.purpose.displayName)}</p>`}
      ${notes.length
        ? html`<ul>
            ${notes.map((note) => html`<li>${note}</li>`)}
          </ul>`
        : nothing}
      ${actions.length
        ? html`<h3>${this.localize.term("contentStudio_blocksToDo")}</h3>
            <ul data-testid="cs-component-editor-actions">
              ${actions.map((action) => html`<li>${action}</li>`)}
            </ul>`
        : nothing}

      ${settings
        ? html`<umbfy-content-studio-block-settings
            data-testid="cs-component-properties"
            .typeKey=${entry.key}
            @changed=${(e: CustomEvent<ComponentIntelligenceEntry>) => this.#onSettingsChanged(e.detail)}
          ></umbfy-content-studio-block-settings>`
        : html`<h3>${this.localize.term("contentStudio_blocksFields")}</h3>
            <div class="scroll" data-testid="cs-component-properties">
              ${entry.properties.length
                ? this.#renderFields(entry)
                : html`<p class="muted">${this.localize.term("contentStudio_blocksNoFields")}</p>`}
            </div>`}

      <details class="more">
        <summary data-testid="cs-component-more">${this.localize.term("contentStudio_blocksTechnical")}</summary>
        <div class="technical">
          <p class="muted">
            ${this.localize.term("contentStudio_blocksAlias", entry.alias)}
          </p>
          <ul data-testid="cs-component-readiness-dimensions">
            ${checks.map(
              ([term, status]) => html`<li>
                ${this.localize.term(term)}:
                ${status === "ready"
                  ? this.localize.term("contentStudio_blocksCheckReady")
                  : this.#readiness(status)}
              </li>`,
            )}
          </ul>
          <h4>${this.localize.term("contentStudio_blocksWhyPurpose")}</h4>
          <p>${entry.purpose.explanation}</p>
          ${entry.purpose.evidence?.length
            ? html`<ul>
                ${entry.purpose.evidence.map((e) => html`<li>${e}</li>`)}
              </ul>`
            : nothing}
          <h4>${this.localize.term("contentStudio_blocksFields")}</h4>
          <ul>
            ${entry.properties.map((p) => html`<li>${p.name}: ${p.alias} · ${p.propertyEditorAlias}</li>`)}
          </ul>
          ${this.#renderPlacement(entry)} ${this.#renderDependencies(entry)}
        </div>
      </details>
    `;
  }

  #renderFields(entry: ComponentIntelligenceEntry) {
    return html`
      <table class="table">
        <thead>
          <tr>
            <th scope="col">${this.localize.term("contentStudio_blocksField")}</th>
            <th scope="col">${this.localize.term("contentStudio_blocksFilledBy")}</th>
            <th scope="col">${this.localize.term("contentStudio_blocksRequired")}</th>
          </tr>
        </thead>
        <tbody>
          ${entry.properties.map(
            (p) => html`<tr>
              <td class="name"><strong>${p.name}</strong></td>
              <td>
                ${this.localize.term(FILLED_BY[p.filledBy ?? "you"] ?? "contentStudio_blocksFilledByYou")}
              </td>
              <td>${p.mandatory ? this.localize.term("contentStudio_blocksRequired") : "—"}</td>
            </tr>`,
          )}
        </tbody>
      </table>
    `;
  }

  #renderPlacement(entry: ComponentIntelligenceEntry) {
    if (!entry.placement.length) return nothing;
    return html`
      <h4>${this.localize.term("contentStudio_blocksPlacement")}</h4>
      <ul data-testid="cs-component-placement">
        ${entry.placement.map(
          (p) => html`
            <li data-testid="cs-component-placement-registration">
              ${p.dataTypeName}
              ${p.readiness ? this.#readiness(p.readiness.overall) : nothing}
              ${p.allowAtRoot === true ? html`· ${this.localize.term("contentStudio_blocksAtRoot")}` : nothing}
              ${p.allowInAreas === true ? html`· ${this.localize.term("contentStudio_blocksInAreas")}` : nothing}
              ${p.acceptedAreas?.length
                ? html`<ul>
                    ${p.acceptedAreas.map(
                      (a) => html`<li>
                        ${a.parentBlockContentTypeAlias || a.parentBlockContentTypeKey.slice(0, 8)} ·
                        ${a.areaAlias || a.areaKey.slice(0, 8)}: ${acceptanceLabel(a.acceptance)}
                      </li>`,
                    )}
                  </ul>`
                : nothing}
            </li>
          `,
        )}
      </ul>
    `;
  }

  #renderDependencies(entry: ComponentIntelligenceEntry) {
    if (!entry.dependencies?.length) return nothing;
    return html`
      <h4>${this.localize.term("contentStudio_blocksInside")}</h4>
      <ul data-testid="cs-component-dependencies">
        ${entry.dependencies.map((d) => html`<li>${d.name} (${d.alias})</li>`)}
      </ul>
    `;
  }

  static override styles = [
    UmbTextStyles,
    contentStudioPageStyles,
    contentStudioSelectStyles,
    css`
      uui-button-group {
        align-self: start;
      }

      .layout {
        display: grid;
        grid-template-columns: minmax(16rem, 22rem) minmax(0, 1fr);
        align-items: start;
        gap: var(--uui-size-space-5);
      }

      @media (max-width: 1100px) {
        .layout {
          grid-template-columns: minmax(0, 1fr);
        }
      }

      .list {
        display: grid;
        gap: var(--uui-size-space-2);
        max-height: 70vh;
        overflow: auto;
      }

      .row {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
        font: inherit;
        text-align: left;
        cursor: pointer;
      }

      .row.active {
        border-color: var(--uui-color-interactive);
        box-shadow: inset 0 0 0 1px var(--uui-color-interactive);
      }

      .row:focus-visible {
        outline: 2px solid var(--uui-color-focus);
      }

      .title {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
      }

      h2,
      h3,
      h4 {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-2);
      }

      h2 {
        margin: 0;
        font-size: var(--uui-type-h4-size);
      }

      h3,
      h4 {
        font-size: var(--uui-type-default-size);
      }

      details.more {
        margin-top: var(--uui-size-space-5);
      }

      .technical li {
        margin-top: var(--uui-size-space-1);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-component-explorer": ContentStudioComponentExplorerElement;
  }
}
