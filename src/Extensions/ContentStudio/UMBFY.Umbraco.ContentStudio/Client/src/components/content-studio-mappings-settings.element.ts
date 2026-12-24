import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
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
  previewImportMappings,
  promoteSuggestion,
  promoteSuggestionsBulk,
  reconfirmMapping,
  updateMapping,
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

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_mappingsForbidden",
  failed: "contentStudio_statusFailed",
};

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

@customElement("umbfy-content-studio-mappings-settings")
export class ContentStudioMappingsSettingsElement extends UmbLitElement {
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
      const first = this.#allTypes().find((type) => type.alias === wanted) ?? this.#allTypes()[0];
      if (first && !this._contentTypeKey) {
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

  #suggestionFor(role: string): SemanticSuggestionView | undefined {
    return this._suggestions.find((s) => s.role === role);
  }

  #strengthLabel(strength: string | undefined | null): string {
    const value = (strength ?? "").toString().trim().toLowerCase();
    switch (value) {
      case "strong":
        return this.localize.term("contentStudio_mappingsStrengthStrong");
      case "moderate":
        return this.localize.term("contentStudio_mappingsStrengthModerate");
      case "weak":
        return this.localize.term("contentStudio_mappingsStrengthWeak");
      case "ambiguous":
        return this.localize.term("contentStudio_mappingsStrengthAmbiguous");
      default:
        return strength?.toString() || "—";
    }
  }

  #roleLabel(role: string): string {
    return semanticRoleLabel((key) => this.localize.term(key), role);
  }

  #eligibleSuggestions(): SemanticSuggestionView[] {
    return this._suggestions.filter(isBulkPromotableSuggestion);
  }

  #isDecidedMapping(mapping: SemanticMappingView): boolean {
    const confidence = (mapping.confidence ?? "").toString().toLowerCase();
    return confidence === "explicit" || confidence === "explicitnone";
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
      if (mapping.id && mapping.id !== EMPTY_GUID && mapping.revision > 0) {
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
      if (mapping.id && mapping.id !== EMPTY_GUID && mapping.revision > 0) {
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

  async #promote(suggestion: SemanticSuggestionView): Promise<void> {
    const type = this.#selectedType();
    if (!type || suggestion.alreadyDecided || !suggestion.propertyAlias) return;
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
        propertyAlias: suggestion.propertyAlias,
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
      <header class="header">
        <h1>${this.localize.term("contentStudio_mappingsTitle")}</h1>
        <p class="tagline">${this.localize.term("contentStudio_mappingsTagline")}</p>
      </header>

      ${this._loading
        ? html`<div class="status" role="status">
            <uui-loader-circle aria-hidden="true"></uui-loader-circle>
            <span>${this.localize.term("contentStudio_statusLoading")}</span>
          </div>`
        : nothing}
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
    const eligible = this.#eligibleSuggestions();
    return html`
      <section class="toolbar">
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
                ${t.name} (${t.alias})
              </option>`,
            )}
          </select>
        </label>
        <uui-button look="secondary" @click=${() => void this.#reload()}>
          ${this.localize.term("contentStudio_refresh")}
        </uui-button>
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-mappings-bulk-approve"
          ?disabled=${this._bulkBusy || eligible.length === 0}
          @click=${() => void this.#bulkApprove()}
        >
          ${this._bulkBusy
            ? this.localize.term("contentStudio_mappingsBulkBusy")
            : this.localize.term("contentStudio_mappingsBulkApprove")}
        </uui-button>
      </section>
      <p class="meta">${this.localize.term("contentStudio_mappingsScopeInstallationWide")}</p>
      <p class="meta">${this.localize.term("contentStudio_mappingsBulkApproveHint")}</p>

      ${this._message ? html`<p class="meta" role="status">${this._message}</p>` : nothing}
      ${this._effective?.driftCount
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_mappingsDrift", String(this._effective.driftCount))}
          </p>`
        : nothing}

      <uui-box headline=${this.localize.term("contentStudio_mappingsSuggestions")}>
        ${this._suggestions.length === 0
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_mappingsSuggestionsEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th scope="col">${this.localize.term("contentStudio_mappingsRole")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsStrength")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsProperty")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsAlternatives")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsActions")}</th>
                </tr>
              </thead>
              <tbody>
                ${this._suggestions.map((s) => this.#renderSuggestionRow(s))}
              </tbody>
            </table>`}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_mappingsEffective")}>
        ${!this._effective || this._effective.mappings.length === 0
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_mappingsEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th scope="col">${this.localize.term("contentStudio_mappingsRole")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsConfidence")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsProperty")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsStatus")}</th>
                  <th scope="col">${this.localize.term("contentStudio_mappingsActions")}</th>
                </tr>
              </thead>
              <tbody>
                ${this._effective.mappings.map((m) => this.#renderRow(m, type))}
              </tbody>
            </table>`}
      </uui-box>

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

  #renderSuggestionRow(suggestion: SemanticSuggestionView) {
    const busy = this._busyRole === suggestion.role || this._bulkBusy;
    const strength = suggestion.strength ?? suggestion.confidence;
    const propertyLabel = suggestion.propertyName
      ? `${suggestion.propertyName} (${suggestion.propertyAlias})`
      : suggestion.propertyAlias;
    const decided = suggestion.alreadyDecided === true;
    const writeOk = suggestion.generationWriteCompatible !== false;
    return html`<tr data-testid=${`cs-mapping-suggestion-${suggestion.role}`}>
      <td>
        <strong>${this.#roleLabel(suggestion.role)}</strong>
        <div class="reason">${suggestion.reason}</div>
        ${decided
          ? html`<div class="meta">${this.localize.term("contentStudio_mappingsAlreadyDecided")}</div>`
          : nothing}
        <div class="meta">
          ${writeOk
            ? this.localize.term("contentStudio_mappingsWriteCompatible")
            : this.localize.term("contentStudio_mappingsWriteIncompatible")}
        </div>
      </td>
      <td>${this.#strengthLabel(strength)}</td>
      <td>${propertyLabel || "—"}</td>
      <td>
        ${(suggestion.alternatives ?? []).length
          ? html`<ul class="alts">
              ${(suggestion.alternatives ?? []).map(
                (alt) => html`<li>
                  <strong
                    >${alt.propertyName
                      ? `${alt.propertyName} (${alt.propertyAlias})`
                      : alt.propertyAlias}</strong
                  >
                  · ${this.#strengthLabel(alt.strength)}
                  <div class="reason">${alt.reason}</div>
                </li>`,
              )}
            </ul>`
          : html`<span class="meta">—</span>`}
      </td>
      <td class="actions">
        ${!decided && writeOk && suggestion.propertyAlias
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#promote(suggestion)}>
              ${this.localize.term("contentStudio_mappingsPromote")}
            </uui-button>`
          : nothing}
      </td>
    </tr>`;
  }

  #renderRow(mapping: SemanticMappingView, type?: ContentTypeProfile) {
    const busy = this._busyRole === mapping.role || this._bulkBusy;
    const suggestion = this.#suggestionFor(mapping.role);
    const properties = type?.properties ?? [];
    const persisted = Boolean(mapping.id && mapping.id !== EMPTY_GUID && mapping.revision > 0);
    const decided = this.#isDecidedMapping(mapping);
    return html`<tr>
      <td>
        <strong>${this.#roleLabel(mapping.role)}</strong>
        ${mapping.reason ? html`<div class="reason">${mapping.reason}</div>` : nothing}
      </td>
      <td>${mapping.confidence}</td>
      <td>
        <select
          ?disabled=${busy}
          @change=${(e: Event) => {
            const alias = (e.target as HTMLSelectElement).value;
            if (alias) void this.#setProperty(mapping, alias);
          }}
        >
          <option value="" .selected=${(mapping.propertyAlias ?? "") === ""}>${this.localize.term("contentStudio_mappingsChooseProperty")}</option>
          ${properties.map(
            (p) => html`<option value=${p.alias} .selected=${p.alias === mapping.propertyAlias}>
              ${p.alias} (${p.kind})
            </option>`,
          )}
        </select>
      </td>
      <td>${mapping.status || "—"}</td>
      <td class="actions">
        <uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#setExplicitNone(mapping)}>
          ${this.localize.term("contentStudio_mappingsExplicitNone")}
        </uui-button>
        ${suggestion && !decided && suggestion.alreadyDecided !== true && mapping.confidence === "suggested"
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#promote(suggestion)}>
              ${this.localize.term("contentStudio_mappingsPromote")}
            </uui-button>`
          : nothing}
        ${persisted && (mapping.status === "NeedsReview" || mapping.status === "Broken")
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#reconfirm(mapping)}>
              ${this.localize.term("contentStudio_mappingsReconfirm")}
            </uui-button>`
          : nothing}
        ${persisted
          ? html`<uui-button look="secondary" compact ?disabled=${busy} @click=${() => void this.#delete(mapping)}>
              ${this.localize.term("contentStudio_mappingsDelete")}
            </uui-button>`
          : nothing}
      </td>
    </tr>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-layout-1);
        padding: var(--uui-size-layout-1);
        max-width: 1200px;
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .tagline,
      .meta,
      .reason,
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

      .alts {
        margin: 0;
        padding-left: 1.1rem;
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
