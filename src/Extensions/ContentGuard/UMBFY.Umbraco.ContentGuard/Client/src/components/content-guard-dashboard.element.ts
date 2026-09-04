import {
  css,
  html,
  nothing,
  customElement,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/document";
import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";
import type {
  ContentHealthIndexStatus,
  ContentHealthItemDto,
  ContentHealthResponseDto,
  ContentHealthStatus,
} from "../api/content-health.api.js";
import { fetchContentHealth } from "../api/content-health.api.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import "../ui/umbfy-package-header.element.js";

const PAGE_SIZE = 25;

@customElement("umbfy-content-guard-dashboard")
export class ContentGuardDashboardElement extends UmbLitElement {
  @state()
  private _loading = false;

  @state()
  private _error = false;

  @state()
  private _response?: ContentHealthResponseDto;

  @state()
  private _skip = 0;

  @state()
  private _findingCode = "";

  @state()
  private _sourceKind = "";

  @state()
  private _culture = "";

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      this._response = await fetchContentHealth(async () => auth.getOpenApiConfiguration(), {
        skip: this._skip,
        take: PAGE_SIZE,
        findingCode: this._findingCode || undefined,
        sourceKind: this._sourceKind || undefined,
        culture: this._culture || undefined,
        signal: this.#abort.signal,
      });
    } catch (error) {
      if ((error as Error)?.name === "AbortError") {
        return;
      }
      this._error = true;
      this._response = undefined;
    } finally {
      this._loading = false;
    }
  }

  #onFilterChange(): void {
    this._skip = 0;
    void this.#load();
  }

  #openSource(item: ContentHealthItemDto): void {
    if (!item.canNavigateSource) {
      return;
    }
    const path =
      item.sourceKind === "media"
        ? UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: item.sourceKey })
        : UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: item.sourceKey });
    history.pushState(null, "", path);
  }

  #statusLabel(status: ContentHealthStatus | undefined): string {
    switch (status) {
      case "healthy":
        return this.localize.term("contentGuard_health_statusHealthy");
      case "issuesFound":
        return this.localize.term("contentGuard_health_statusIssues");
      case "restrictedOnly":
        return this.localize.term("contentGuard_health_statusRestricted");
      case "indeterminate":
        return this.localize.term("contentGuard_health_statusIndeterminate");
      default:
        return "";
    }
  }

  #indexLabel(status: ContentHealthIndexStatus | undefined): string {
    switch (status) {
      case "healthy":
        return this.localize.term("contentGuard_health_indexHealthy");
      case "rebuilding":
        return this.localize.term("contentGuard_health_indexRebuilding");
      case "unhealthy":
        return this.localize.term("contentGuard_health_indexUnhealthy");
      case "unavailable":
        return this.localize.term("contentGuard_health_indexUnavailable");
      default:
        return "";
    }
  }

  override render() {
    const response = this._response;
    const summary = response?.summary;

    return html`
      <div class="root">
        <umbfy-package-header
          mode="page"
          .title=${this.localize.term("contentGuard_brand_packageName")}
          .feature=${this.localize.term("contentGuard_health_title")}
          .subtitle=${this.localize.term("contentGuard_health_intro")}
          show-attribution
        ></umbfy-package-header>
        <uui-box>
        ${this._loading
          ? html`<p>${this.localize.term("contentGuard_health_loading")}</p>`
          : nothing}
        ${this._error
          ? html`<p class="error">${this.localize.term("contentGuard_health_error")}</p>`
          : nothing}

        ${response
          ? html`
              <div class="summary">
                <p class="status status--${response.status}">
                  ${this.#statusLabel(response.status)}
                </p>
                <p class="index index--${response.indexStatus}">
                  ${this.#indexLabel(response.indexStatus)}
                </p>
                ${summary
                  ? html`
                      <p>
                        ${this.localize.term(
                          "contentGuard_health_visibleCount",
                          String(summary.visibleIssueCount),
                        )}
                      </p>
                      <ul class="counts">
                        <li>
                          ${this.localize.term("contentGuard_health_codeMissing")}:
                          ${summary.missingTargetCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeTrashed")}:
                          ${summary.trashedTargetCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeUnpublished")}:
                          ${summary.unpublishedTargetCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeMedia")}:
                          ${summary.unavailableMediaCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeUnresolvable")}:
                          ${summary.unresolvableDependencyCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeCultureMissing")}:
                          ${summary.targetCultureMissingCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeCultureUnpublished")}:
                          ${summary.targetCultureUnpublishedCount}
                        </li>
                        <li>
                          ${this.localize.term("contentGuard_health_codeCultureFallback")}:
                          ${summary.cultureFallbackUnavailableCount}
                        </li>
                      </ul>
                      ${summary.hasRestrictedFindings
                        ? html`<p class="restricted">
                            ${this.localize.term("contentGuard_health_restricted")}
                          </p>`
                        : nothing}
                    `
                  : nothing}
              </div>

              ${response.status === "healthy" && response.indexStatus === "healthy"
                ? html`<p>${this.localize.term("contentGuard_health_emptyHealthy")}</p>`
                : nothing}
              ${response.status === "restrictedOnly"
                ? html`<p>${this.localize.term("contentGuard_health_emptyRestricted")}</p>`
                : nothing}
              ${response.status === "indeterminate"
                ? html`<p class="error">
                    ${this.localize.term("contentGuard_health_emptyIndeterminate")}
                  </p>`
                : nothing}

              <div class="filters">
                <label>
                  ${this.localize.term("contentGuard_health_filterFinding")}
                  <select
                    .value=${this._findingCode}
                    @change=${(e: Event) => {
                      this._findingCode = (e.target as HTMLSelectElement).value;
                      this.#onFilterChange();
                    }}>
                    <option value="">${this.localize.term("contentGuard_health_filterAll")}</option>
                    <option value="MissingTarget">MissingTarget</option>
                    <option value="TrashedTarget">TrashedTarget</option>
                    <option value="UnpublishedTarget">UnpublishedTarget</option>
                    <option value="UnavailableMedia">UnavailableMedia</option>
                    <option value="UnresolvableDependency">UnresolvableDependency</option>
                    <option value="TargetCultureMissing">TargetCultureMissing</option>
                    <option value="TargetCultureUnpublished">TargetCultureUnpublished</option>
                    <option value="CultureFallbackUnavailable">CultureFallbackUnavailable</option>
                  </select>
                </label>
                <label>
                  ${this.localize.term("contentGuard_health_filterSourceKind")}
                  <select
                    .value=${this._sourceKind}
                    @change=${(e: Event) => {
                      this._sourceKind = (e.target as HTMLSelectElement).value;
                      this.#onFilterChange();
                    }}>
                    <option value="">${this.localize.term("contentGuard_health_filterAll")}</option>
                    <option value="content">content</option>
                    <option value="media">media</option>
                  </select>
                </label>
                <label>
                  ${this.localize.term("contentGuard_health_filterCulture")}
                  <input
                    type="text"
                    .value=${this._culture}
                    @change=${(e: Event) => {
                      this._culture = (e.target as HTMLInputElement).value.trim();
                      this.#onFilterChange();
                    }} />
                </label>
              </div>

              ${response.items.length
                ? html`
                    <ul class="issues">
                      ${response.items.map(
                        (item) => html`
                          <li>
                            <div class="issue-head">
                              <strong>${item.sourceName}</strong>
                              <span>${item.findingCode}</span>
                            </div>
                            <div class="issue-meta">
                              <span>${item.propertyName || item.propertyAlias}</span>
                              ${resolveReferenceLabel(item.dependencyPathDisplay)
                                ? html`<span>${resolveReferenceLabel(item.dependencyPathDisplay)}</span>`
                                : nothing}
                              ${item.culture ? html`<span>${item.culture}</span>` : nothing}
                              ${item.effectiveCulture
                                ? html`<span>
                                    ${this.localize.term(
                                      "contentGuard_health_effectiveCulture",
                                      item.effectiveCulture,
                                    )}
                                  </span>`
                                : nothing}
                              ${item.targetState
                                ? html`<span>${item.targetState}</span>`
                                : nothing}
                              ${item.targetName
                                ? html`<span>${item.targetName}</span>`
                                : item.hasRestrictedFinding
                                  ? html`<span class="restricted">
                                      ${this.localize.term("contentGuard_health_restrictedTarget")}
                                    </span>`
                                  : nothing}
                            </div>
                            ${item.canNavigateSource
                              ? html`
                                  <uui-button
                                    look="secondary"
                                    label=${this.localize.term("contentGuard_health_openSource")}
                                    @click=${() => this.#openSource(item)}></uui-button>
                                `
                              : nothing}
                          </li>
                        `,
                      )}
                    </ul>
                    <div class="pager">
                      <uui-button
                        look="secondary"
                        ?disabled=${this._skip <= 0 || this._loading}
                        label=${this.localize.term("contentGuard_whereUsed_previous")}
                        @click=${() => {
                          this._skip = Math.max(0, this._skip - PAGE_SIZE);
                          void this.#load();
                        }}></uui-button>
                      <span>
                        ${this.localize.term(
                          "contentGuard_whereUsed_pageStatus",
                          String(response.visibleTotal === 0 ? 0 : response.skip + 1),
                          String(Math.min(response.skip + response.items.length, response.visibleTotal)),
                          String(response.visibleTotal),
                        )}
                      </span>
                      <uui-button
                        look="secondary"
                        ?disabled=${this._skip + PAGE_SIZE >= response.visibleTotal || this._loading}
                        label=${this.localize.term("contentGuard_whereUsed_next")}
                        @click=${() => {
                          this._skip = this._skip + PAGE_SIZE;
                          void this.#load();
                        }}></uui-button>
                    </div>
                  `
                : nothing}
            `
          : nothing}

        <p class="hints">
          ${this.localize.term("contentGuard_whereUsed_dashboardWhereUsedHint")}
        </p>
      </uui-box>
      </div>
    `;
  }

  static override readonly styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }

    .root {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }

    .error,
    .restricted {
      color: var(--uui-color-danger);
    }

    .status,
    .index {
      font-weight: 600;
    }

    .status--indeterminate,
    .index--unhealthy,
    .index--unavailable,
    .index--rebuilding {
      color: var(--uui-color-danger);
    }

    .status--issuesFound {
      color: var(--uui-color-warning, #ad7a00);
    }

    .counts {
      margin: 0;
      padding-left: 1.2rem;
    }

    .filters {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      margin: var(--uui-size-space-5) 0;
    }

    .filters label {
      display: grid;
      gap: 0.25rem;
    }

    .issues {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }

    .issues li {
      border-top: 1px solid var(--uui-color-border);
      padding-top: var(--uui-size-space-3);
      display: grid;
      gap: 0.35rem;
    }

    .issue-head,
    .issue-meta,
    .pager {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: center;
    }

    .hints {
      opacity: 0.85;
      margin-top: var(--uui-size-layout-1);
    }
  `;
}

export default ContentGuardDashboardElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-dashboard": ContentGuardDashboardElement;
  }
}
