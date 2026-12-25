import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchContentStudioSchema,
  type ContentStudioSchema,
  type ContentTypeProfile,
} from "../api/content-studio-intelligence.api.js";
import {
  applyImportMappings,
  createMapping,
  deleteMapping,
  exportMappings,
  fetchEffectiveMappings,
  fetchMappingSuggestions,
  isBulkPromotableSuggestion,
  isOwnMapping,
  mappingSetBy,
  needsCheck,
  needsChoice as suggestionNeedsChoice,
  previewImportMappings,
  promoteSuggestion,
  promoteSuggestionsBulk,
  reconfirmMapping,
  updateMapping,
  type MappingSetBy,
  type SemanticEffectiveMappingsResponse,
  type SemanticImportPreviewResult,
  type SemanticMappingExportDocument,
  type SemanticMappingView,
  type SemanticSuggestionView,
} from "../api/content-studio-mappings.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import { semanticRoleLabel } from "./studio/semantic-role-labels.js";
import { contentStudioSelectStyles } from "../ui/select.js";
import "./content-studio-ai-mapping.element.js";
import "./content-studio-block-settings.element.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_mappingsForbidden",
  failed: "contentStudio_statusFailed",
};

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

/** Cannot be a property alias. */
const NOT_USED = "-";

const SET_BY_TERMS: Record<MappingSetBy, string> = {
  you: "contentStudio_mappingsSetByYou",
  ai: "contentStudio_mappingsSetByAi",
  none: "contentStudio_mappingsSetByYou",
  automatic: "contentStudio_mappingsSetByAutomatic",
  shared: "contentStudio_mappingsSetByShared",
  open: "contentStudio_mappingsSetByNobody",
};

@customElement("umbfy-content-studio-mappings-settings")
export class ContentStudioMappingsSettingsElement extends UmbLitElement {
  /** Shows only this type, without the type picker and the import, for use inside the type's own editor. */
  @property({ attribute: false })
  typeKey?: string;

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _schema?: ContentStudioSchema;

  @state()
  private _contentTypeKey = "";

  @state()
  private _effective?: SemanticEffectiveMappingsResponse;

  @state()
  private _suggestions: SemanticSuggestionView[] = [];

  @state()
  private _busyRole?: string;

  @state()
  private _bulkBusy = false;

  @state()
  private _message?: string;

  @state()
  private _importText = "";

  @state()
  private _importPreview?: SemanticImportPreviewResult;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#bootstrap();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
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

  async #bootstrap(): Promise<void> {
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;
    this._message = undefined;

    try {
      this._schema = await fetchContentStudioSchema(() => this.#authConfig(), abort.signal);
      // A link from another screen can name the type to work on.
      const wanted = new URLSearchParams(globalThis.location?.search ?? "").get("type");
      if (this.typeKey) this._contentTypeKey = this.#allTypes().some((t) => t.key === this.typeKey) ? this.typeKey : "";
      const first = this.#allTypes().find((type) => type.alias === wanted) ?? this.#allTypes()[0];
      if (first && !this._contentTypeKey && !this.typeKey) {
        this._contentTypeKey = first.key;
      }
      if (this._contentTypeKey) {
        await this.#loadMappings(abort.signal);
      }
    } catch (error) {
      if (abort.signal.aborted) return;
      this._error = requestErrorKind(error);
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  #allTypes(): ContentTypeProfile[] {
    if (!this._schema) return [];
    return [...this._schema.documentTypes, ...this._schema.elementTypes];
  }

  #selectedType(): ContentTypeProfile | undefined {
    return this.#allTypes().find((t) => t.key === this._contentTypeKey);
  }

  async #loadMappings(signal?: AbortSignal): Promise<void> {
    if (!this._contentTypeKey) return;
    const [effective, suggestions] = await Promise.all([
      fetchEffectiveMappings(() => this.#authConfig(), this._contentTypeKey, EMPTY_GUID, undefined, signal),
      fetchMappingSuggestions(
        () => this.#authConfig(),
        this._contentTypeKey,
        { siteRootKey: EMPTY_GUID, includeAlreadyDecided: true },
        signal,
      ),
    ]);
    this._effective = effective;
    this._suggestions = suggestions;
  }

  async #reload(): Promise<void> {
    this._loading = true;
    this._error = undefined;
    try {
      await this.#loadMappings();
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._loading = false;
    }
  }

  #roleLabel(role: string): string {
    return semanticRoleLabel((key) => this.localize.term(key), role);
  }

  #eligibleSuggestions(): SemanticSuggestionView[] {
    return this.#openSuggestions().filter(isBulkPromotableSuggestion);
  }

  /** Only what Content Studio could not settle by itself. */
  #openSuggestions(): SemanticSuggestionView[] {
    return this._suggestions.filter((s) => suggestionNeedsChoice(s, this._effective?.mappings ?? []));
  }

  async #setProperty(mapping: SemanticMappingView, propertyAlias: string): Promise<void> {
    const type = this.#selectedType();
    if (!type) return;
    this._busyRole = mapping.role;
    this._message = undefined;
    try {
      const request = {
        siteRootKey: EMPTY_GUID,
        scopeKind: type.isElement ? "ElementType" : "DocumentType",
        contentTypeKey: type.key,
        contentTypeAlias: type.alias,
        role: mapping.role,
        disposition: "Property",
        propertyAlias,
      };
      if (isOwnMapping(mapping)) {
        await updateMapping(() => this.#authConfig(), mapping.id, {
          ...request,
          expectedRevision: mapping.revision,
        });
      } else {
        await createMapping(() => this.#authConfig(), request);
      }
      await this.#loadMappings();
      this._message = this.localize.term("contentStudio_mappingsSaved");
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyRole = undefined;
    }
  }

  async #setExplicitNone(mapping: SemanticMappingView): Promise<void> {
    const type = this.#selectedType();
    if (!type) return;
    this._busyRole = mapping.role;
    this._message = undefined;
    try {
      const request = {
        siteRootKey: EMPTY_GUID,
        scopeKind: type.isElement ? "ElementType" : "DocumentType",
        contentTypeKey: type.key,
        contentTypeAlias: type.alias,
        role: mapping.role,
        disposition: "None",
      };
      if (isOwnMapping(mapping)) {
        await updateMapping(() => this.#authConfig(), mapping.id, {
          ...request,
          expectedRevision: mapping.revision,
        });
      } else {
        await createMapping(() => this.#authConfig(), request);
      }
      await this.#loadMappings();
      this._message = this.localize.term("contentStudio_mappingsSaved");
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyRole = undefined;
    }
  }

  async #promote(suggestion: SemanticSuggestionView, propertyAlias: string): Promise<void> {
    const type = this.#selectedType();
    if (!type || !propertyAlias) return;
    this._busyRole = suggestion.role;
    this._message = undefined;
    try {
      await promoteSuggestion(() => this.#authConfig(), {
        siteRootKey: EMPTY_GUID,
        scopeKind: type.isElement ? "ElementType" : "DocumentType",
        contentTypeKey: type.key,
        contentTypeAlias: type.alias,
        role: suggestion.role,
        disposition: "Property",
        propertyAlias,
      });
      await this.#loadMappings();
      this._message = this.localize.term("contentStudio_mappingsPromoted");
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyRole = undefined;
    }
  }

  async #bulkApprove(): Promise<void> {
    const type = this.#selectedType();
    const eligible = this.#eligibleSuggestions();
    if (!type || eligible.length === 0) return;
    this._bulkBusy = true;
    this._message = undefined;
    try {
      const result = await promoteSuggestionsBulk(() => this.#authConfig(), {
        expectedContentTypeKey: type.key,
        items: eligible.map((s) => ({
          siteRootKey: EMPTY_GUID,
          scopeKind: type.isElement ? "ElementType" : "DocumentType",
          contentTypeKey: type.key,
          contentTypeAlias: type.alias,
          role: s.role,
          disposition: "Property",
          propertyAlias: s.propertyAlias,
        })),
      });
      await this.#loadMappings();
      this._message = this.localize.term(
        "contentStudio_mappingsBulkApproved",
        String(result.created.length),
        String(result.skipped.length),
        String(result.failures.length),
      );
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._bulkBusy = false;
    }
  }

  async #reconfirm(mapping: SemanticMappingView): Promise<void> {
    if (!mapping.id || mapping.revision <= 0) return;
    this._busyRole = mapping.role;
    this._message = undefined;
    try {
      await reconfirmMapping(() => this.#authConfig(), mapping.id, mapping.revision);
      await this.#loadMappings();
      this._message = this.localize.term("contentStudio_mappingsReconfirmed");
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyRole = undefined;
    }
  }

  async #delete(mapping: SemanticMappingView): Promise<void> {
    if (!mapping.id || mapping.revision <= 0) return;
    this._busyRole = mapping.role;
    this._message = undefined;
    try {
      await deleteMapping(() => this.#authConfig(), mapping.id, mapping.revision);
      await this.#loadMappings();
      this._message = this.localize.term("contentStudio_mappingsDeleted");
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyRole = undefined;
    }
  }

  async #export(): Promise<void> {
    this._message = undefined;
    try {
      const document = await exportMappings(() => this.#authConfig(), EMPTY_GUID);
      this._importText = JSON.stringify(document, null, 2);
      this._message = this.localize.term("contentStudio_mappingsExported");
    } catch (error) {
      this._error = requestErrorKind(error);
    }
  }

  async #previewImport(): Promise<void> {
    this._message = undefined;
    this._importPreview = undefined;
    try {
      const document = JSON.parse(this._importText) as SemanticMappingExportDocument;
      this._importPreview = await previewImportMappings(() => this.#authConfig(), document);
    } catch (error) {
      this._error = requestErrorKind(error);
    }
  }

  async #applyImport(): Promise<void> {
    this._message = undefined;
    try {
      const document = JSON.parse(this._importText) as SemanticMappingExportDocument;
      const result = await applyImportMappings(() => this.#authConfig(), document);
      this._message = this.localize.term(
        "contentStudio_mappingsImportApplied",
        String(result.createdMappings),
        String(result.createdGuidance),
      );
      this._importPreview = undefined;
      await this.#loadMappings();
    } catch (error) {
      this._error = requestErrorKind(error);
    }
  }

  override render() {
    return html`
      ${this.typeKey
        ? nothing
        : html`<header class="header">
            <h2>${this.localize.term("contentStudio_mappingsTitle")}</h2>
            <p class="tagline">${this.localize.term("contentStudio_mappingsTagline")}</p>
          </header>`}

      ${this._loading
        ? html`<div class="status" role="status">
            <uui-loader-circle aria-hidden="true"></uui-loader-circle>
            <span>${this.localize.term("contentStudio_statusLoading")}</span>
          </div>`
        : nothing}
      ${this.typeKey || !this._schema?.documentTypes.length ? nothing : this.#renderAi()}
      ${this._error
        ? html`<div class="status" role="alert">
            <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
            ${this._error === "failed"
              ? html`<uui-button look="secondary" @click=${() => void this.#bootstrap()}>
                  ${this.localize.term("contentStudio_statusRetry")}
                </uui-button>`
              : nothing}
          </div>`
        : nothing}
      ${!this._loading && !this._error ? this.#renderBody() : nothing}
    `;
  }

  #renderBody() {
    const types = this.#allTypes();
    if (types.length === 0) {
      return html`<p class="empty-inline">${this.localize.term("contentStudio_mappingsNoTypes")}</p>`;
    }

    const type = this.#selectedType();
    if (!type) return html`<p class="empty-inline">${this.localize.term("contentStudio_mappingsSaveTypeFirst")}</p>`;

    const eligible = this.#eligibleSuggestions();
    const suggested = new Set(this.#openSuggestions().map((s) => s.role));
    const mappings = this._effective?.mappings ?? [];
    // A block needs no mapping, so it never asks for a choice.
    const needsChoice = type.isElement ? [] : mappings.filter((m) => suggested.has(m.role) || needsCheck(m));
    const inUse = type.isElement ? [] : mappings.filter((m) => !needsChoice.includes(m) && mappingSetBy(m) !== "open");
    const unused = mappings.filter((m) => !needsChoice.includes(m) && !inUse.includes(m));
    return html`
      ${this.typeKey ? nothing : html`<section class="toolbar">
        <label>
          <span>${this.localize.term("contentStudio_mappingsContentType")}</span>
          <select
            @change=${(e: Event) => {
              this._contentTypeKey = (e.target as HTMLSelectElement).value;
              void this.#reload();
            }}
          >
            ${types.map(
              (t) => html`<option value=${t.key} .selected=${t.key === this._contentTypeKey}>
                ${t.name}
              </option>`,
            )}
          </select>
        </label>
        <uui-button look="secondary" @click=${() => void this.#reload()}>
          ${this.localize.term("contentStudio_refresh")}
        </uui-button>
      </section>`}
      ${type.isElement
        ? html`<uui-box headline=${this.localize.term("contentStudio_blockSettingsTitle")}>
            <umbfy-content-studio-block-settings .typeKey=${type.key}></umbfy-content-studio-block-settings>
          </uui-box>`
        : nothing}
      <p class="meta">
        ${type.isElement ? nothing : this.localize.term("contentStudio_mappingsAutomaticIntro")}
        ${this.localize.term("contentStudio_mappingsScopeInstallationWide")}
      </p>

      ${this._message ? html`<p class="meta" role="status">${this._message}</p>` : nothing}
      ${this._effective?.driftCount
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_mappingsDrift", String(this._effective.driftCount))}
          </p>`
        : nothing}

      ${this.typeKey && !type.isElement ? this.#renderAi(type.key) : nothing}
      ${needsChoice.length === 0
        ? nothing
        : html`<uui-box headline=${this.localize.term("contentStudio_mappingsSuggestions")} data-testid="cs-mappings-open">
            <div class="toolbar intro">
              <p class="meta">${this.localize.term("contentStudio_mappingsBulkApproveHint")}</p>
              ${eligible.length < 2
                ? nothing
                : html`<uui-button
                    look="primary"
                    data-testid="cs-mappings-bulk-approve"
                    ?disabled=${this._bulkBusy}
                    @click=${() => void this.#bulkApprove()}
                  >
                    ${this._bulkBusy
                      ? this.localize.term("contentStudio_mappingsBulkBusy")
                      : this.localize.term("contentStudio_mappingsBulkApprove")}
                  </uui-button>`}
            </div>
            ${this.#renderTable(needsChoice, type)}
          </uui-box>`}
      ${inUse.length === 0
        ? nothing
        : html`<uui-box headline=${this.localize.term("contentStudio_mappingsEffective")}>
            ${this.#renderTable(inUse, type)}
          </uui-box>`}
      ${unused.length === 0
        ? nothing
        : html`<uui-box>
            <details ?open=${!type.isElement && needsChoice.length + inUse.length === 0}>
              <summary>
                ${this.localize.term(type.isElement ? "contentStudio_mappingsAsPart" : "contentStudio_mappingsUnused")}
              </summary>
              <p class="meta">
                ${this.localize.term(type.isElement ? "contentStudio_mappingsAsPartHint" : "contentStudio_mappingsUnusedHint")}
              </p>
              ${this.#renderTable(unused, type)}
            </details>
          </uui-box>`}

      ${this.typeKey ? nothing : this.#renderImportExport()}
    `;
  }

  /** On a type's own tab it is about that type, in Settings about every page type. */
  #renderAi(typeKey?: string) {
    return html`<umbfy-content-studio-ai-mapping
      .typeKey=${typeKey}
      .openRoles=${this._effective?.mappings.filter((m) => mappingSetBy(m) === "open").length ?? 0}
      @mapped=${() => {
        this._message = undefined;
        void this.#loadMappings();
      }}
    ></umbfy-content-studio-ai-mapping>`;
  }

  #renderImportExport() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_mappingsImportExport")}>
        <p class="meta">${this.localize.term("contentStudio_mappingsImportHelp")}</p>
        <div class="toolbar">
          <uui-button look="secondary" @click=${() => void this.#export()}>
            ${this.localize.term("contentStudio_mappingsExport")}
          </uui-button>
          <uui-button look="secondary" @click=${() => void this.#previewImport()}>
            ${this.localize.term("contentStudio_mappingsImportPreview")}
          </uui-button>
          <uui-button look="primary" @click=${() => void this.#applyImport()}>
            ${this.localize.term("contentStudio_mappingsImportApply")}
          </uui-button>
        </div>
        <textarea
          class="import"
          .value=${this._importText}
          @input=${(e: Event) => {
            this._importText = (e.target as HTMLTextAreaElement).value;
          }}
          aria-label=${this.localize.term("contentStudio_mappingsImportExport")}
        ></textarea>
        ${this._importPreview
          ? html`<p class="meta" role="status">
              ${this.localize.term(
                "contentStudio_mappingsImportPreviewResult",
                String(this._importPreview.acceptedCount),
                String(this._importPreview.rejectedCount),
              )}
              ${this._importPreview.issues.length
                ? html`<ul>
                    ${this._importPreview.issues.map((issue) => html`<li>${issue}</li>`)}
                  </ul>`
                : nothing}
            </p>`
          : nothing}
      </uui-box>
    `;
  }

  #renderTable(mappings: SemanticMappingView[], type: ContentTypeProfile) {
    return html`<table class="table">
      <thead>
        <tr>
          <th scope="col">${this.localize.term("contentStudio_mappingsRole")}</th>
          <th scope="col">${this.localize.term("contentStudio_mappingsProperty")}</th>
          <th scope="col">${this.localize.term("contentStudio_mappingsSetBy")}</th>
          <th scope="col">${this.localize.term("contentStudio_mappingsActions")}</th>
        </tr>
      </thead>
      <tbody>
        ${mappings.map((m) => this.#renderRow(m, type))}
      </tbody>
    </table>`;
  }

  /** One button for each field that could fit, best first. */
  #renderChoices(suggestion: SemanticSuggestionView, busy: boolean) {
    const fits = [suggestion, ...(suggestion.alternatives ?? [])].filter((c) => c.generationWriteCompatible !== false);
    return fits.map(
      (choice) => html`<uui-button
        look="secondary"
        compact
        title=${choice.propertyAlias}
        ?disabled=${busy}
        @click=${() => void this.#promote(suggestion, choice.propertyAlias)}
      >
        ${this.localize.term("contentStudio_mappingsPromote", choice.propertyName || choice.propertyAlias)}
      </uui-button>`,
    );
  }

  #renderRow(mapping: SemanticMappingView, type: ContentTypeProfile) {
    const busy = this._busyRole === mapping.role || this._bulkBusy;
    const own = isOwnMapping(mapping);
    const setBy = mappingSetBy(mapping);
    const suggestion = this.#openSuggestions().find((s) => s.role === mapping.role);
    // A suggestion that is not in use must not look as if it were chosen.
    const inUse = setBy === "open" ? "" : (mapping.propertyAlias ?? "");
    const label = this.#roleLabel(mapping.role);
    return html`<tr data-testid=${`cs-mapping-${mapping.role}`}>
      <td><strong>${label}</strong></td>
      <td>
        <select
          aria-label=${label}
          ?disabled=${busy}
          @change=${(e: Event) => {
            const value = (e.target as HTMLSelectElement).value;
            if (value === NOT_USED) void this.#setExplicitNone(mapping);
            else if (value) void this.#setProperty(mapping, value);
          }}
        >
          <option value="" disabled .selected=${setBy !== "none" && inUse === ""}>
            ${this.localize.term("contentStudio_mappingsChooseProperty")}
          </option>
          <option value=${NOT_USED} .selected=${setBy === "none"}>
            ${this.localize.term("contentStudio_mappingsExplicitNone")}
          </option>
          ${type.properties.map(
            (p) => html`<option value=${p.alias} .selected=${setBy !== "none" && p.alias === inUse}>
              ${p.name || p.alias} (${p.alias})
            </option>`,
          )}
        </select>
      </td>
      <td>
        ${needsCheck(mapping)
          ? html`<uui-tag color="warning">${this.localize.term("contentStudio_mappingsNeedsCheck")}</uui-tag>`
          : html`<uui-tag look="secondary" data-set-by=${setBy}>${this.localize.term(SET_BY_TERMS[setBy])}</uui-tag>`}
      </td>
      <td>
        <div class="actions">
        ${suggestion ? this.#renderChoices(suggestion, busy) : nothing}
        ${own && mapping.status === "NeedsReview"
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#reconfirm(mapping)}>
              ${this.localize.term("contentStudio_mappingsReconfirm")}
            </uui-button>`
          : nothing}
        ${own
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#delete(mapping)}>
              ${this.localize.term("contentStudio_mappingsDelete")}
            </uui-button>`
          : nothing}
        </div>
      </td>
    </tr>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      .header h2 {
        margin: 0;
        font-size: var(--uui-type-h4-size);
      }

      .tagline,
      .meta,
      .empty-inline {
        color: var(--uui-color-text-alt);
      }

      .tagline {
        margin: var(--uui-size-space-2) 0 0;
      }

      .status,
      .toolbar,
      .actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: end;
      }

      .toolbar label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }

      .intro {
        justify-content: space-between;
        align-items: center;
      }

      .toolbar select {
        min-width: 16rem;
      }

      .warn {
        color: var(--uui-color-warning-standalone);
      }

      .table {
        width: 100%;
        border-collapse: collapse;
      }

      .table th,
      .table td {
        text-align: left;
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: top;
      }

      .table th:first-child {
        width: 20%;
      }

      .table th:nth-child(2) {
        width: 40%;
      }

      .table td {
        vertical-align: middle;
      }

      .actions {
        align-items: center;
      }

      .meta {
        margin: 0;
      }

      summary {
        cursor: pointer;
        font-weight: bold;
      }

      details .meta {
        margin: var(--uui-size-space-3) 0;
      }

      .import {
        width: 100%;
        min-height: 12rem;
        margin-top: var(--uui-size-space-3);
        font-family: var(--uui-font-family-monospace, monospace);
      }
    `,
  ];
}

export default ContentStudioMappingsSettingsElement;
export { ContentStudioMappingsSettingsElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-mappings-settings": ContentStudioMappingsSettingsElement;
  }
}
