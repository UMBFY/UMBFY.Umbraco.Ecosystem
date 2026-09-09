import {
  css,
  html,
  nothing,
  customElement,
  state,
  property,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_DOCUMENT_ENTITY_TYPE } from "@umbraco-cms/backoffice/document";
import { UMB_MEDIA_ENTITY_TYPE } from "@umbraco-cms/backoffice/media";
import { UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/document";
import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";
import type {
  WhereUsedItemDto,
  WhereUsedPublishedState,
  WhereUsedResponseDto,
  WhereUsedSourceKind,
} from "../api/where-used.api.js";
import { fetchWhereUsed } from "../api/where-used.api.js";
import { contentGuardRealtimeClient } from "../services/content-guard-realtime.client.js";
import { resolveEditorDisplayName } from "../ui/display-name.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import "../ui/umbfy-package-header.element.js";
import "../ui/umbfy-feature-shell.element.js";
import "../ui/umbfy-status-badge.element.js";
import "../ui/umbfy-empty-state.element.js";
import "../ui/umbfy-relationship-row.element.js";

const PAGE_SIZE = 25;

@customElement("umbfy-content-guard-where-used")
export class ContentGuardWhereUsedElement extends UmbLitElement {
  @property({ type: String })
  targetKind: WhereUsedSourceKind = "content";

  @state()
  private _loading = false;

  @state()
  private _error = false;

  @state()
  private _response?: WhereUsedResponseDto;

  @state()
  private _skip = 0;

  #unique?: string;
  #abort?: AbortController;
  #loadGeneration = 0;
  #unsubInvalidation?: () => void;

  constructor() {
    super();

    this.#unsubInvalidation = contentGuardRealtimeClient.onInvalidationDebounced(() => {
      if (!this.#unique) {
        return;
      }
      void this.#load({ background: true });
    });

    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (entity) => {
      if (!entity) {
        return;
      }

      this.#applyEntityType(entity.getEntityType());

      this.observe(entity.unique, (unique) => {
        const next = unique ? String(unique) : undefined;
        this.#applyEntityType(entity.getEntityType());
        if (next === this.#unique) {
          return;
        }
        this.#unique = next;
        this._skip = 0;
        void this.#load();
      });
    });
  }

  #applyEntityType(entityType: string | undefined): void {
    if (entityType === UMB_MEDIA_ENTITY_TYPE) {
      this.targetKind = "media";
    } else if (entityType === UMB_DOCUMENT_ENTITY_TYPE) {
      this.targetKind = "content";
    }
  }

  override disconnectedCallback(): void {
    this.#unsubInvalidation?.();
    this.#unsubInvalidation = undefined;
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(options?: { background?: boolean }): Promise<void> {
    this.#abort?.abort();
    if (!this.#unique) {
      this._response = undefined;
      return;
    }

    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      this._error = true;
      return;
    }

    const generation = ++this.#loadGeneration;
    this.#abort = new AbortController();
    if (!options?.background) {
      this._loading = true;
    }
    this._error = false;

    try {
      const response = await fetchWhereUsed(async () => auth.getOpenApiConfiguration(), {
        targetKey: this.#unique,
        targetKind: this.targetKind,
        skip: this._skip,
        take: PAGE_SIZE,
        signal: this.#abort.signal,
      });
      if (generation !== this.#loadGeneration) {
        return;
      }
      this._response = response;
    } catch (error) {
      if ((error as Error)?.name === "AbortError") {
        return;
      }
      if (generation !== this.#loadGeneration) {
        return;
      }
      this._error = true;
    } finally {
      if (generation === this.#loadGeneration) {
        this._loading = false;
      }
    }
  }

  #previous(): void {
    this._skip = Math.max(0, this._skip - PAGE_SIZE);
    void this.#load();
  }

  #next(): void {
    if (!this._response) {
      return;
    }
    if (this._skip + PAGE_SIZE >= this._response.total) {
      return;
    }
    this._skip += PAGE_SIZE;
    void this.#load();
  }

  #openSource(item: WhereUsedItemDto): void {
    if (!item.canNavigate) {
      return;
    }

    const path =
      item.sourceKind === "media"
        ? UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({
            unique: item.sourceKey,
          })
        : UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN.generateAbsolute({
            unique: item.sourceKey,
          });

    history.pushState(null, "", path);
  }

  #stateLabel(state: WhereUsedPublishedState): string {
    switch (state) {
      case "Published":
        return this.localize.term("contentGuard_whereUsed_statePublished");
      case "Draft":
        return this.localize.term("contentGuard_whereUsed_stateDraft");
      case "Trashed":
        return this.localize.term("contentGuard_whereUsed_stateTrashed");
      default:
        return this.localize.term("contentGuard_whereUsed_stateMissing");
    }
  }

  #stateColor(
    state: WhereUsedPublishedState,
  ): "positive" | "warning" | "danger" | "default" {
    switch (state) {
      case "Published":
        return "positive";
      case "Draft":
        return "warning";
      case "Trashed":
        return "danger";
      default:
        return "default";
    }
  }

  override render() {
    return html`
      <umbfy-feature-shell>
        <umbfy-package-header
          mode="page"
          .title=${this.localize.term("contentGuard_brand_packageName")}
          .feature=${this.localize.term("contentGuard_whereUsed_title")}
          .subtitle=${this.localize.term("contentGuard_whereUsed_intro")}
        ></umbfy-package-header>
        ${this.#renderBody()}
      </umbfy-feature-shell>
    `;
  }

  #renderBody() {
    if (this._loading && !this._response) {
      return html`<uui-loader-bar></uui-loader-bar>
        <p>${this.localize.term("contentGuard_whereUsed_loading")}</p>`;
    }

    if (this._error) {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_whereUsed_error")}
      ></umbfy-empty-state>`;
    }

    if (!this._response) {
      return nothing;
    }

    return html`
      ${this._response.indexMayBeStale
        ? html`<uui-box class="warning">
            <p>${this.localize.term("contentGuard_whereUsed_indexStaleWarning")}</p>
          </uui-box>`
        : nothing}
      ${this.#renderSummary(this._response)}
      ${this._response.total === 0
        ? this.#renderEmpty()
        : html`
            <div class="list">
              ${this._response.items.map((item) => this.#renderItem(item))}
            </div>
            ${this.#renderPagination(this._response)}
          `}
    `;
  }

  #renderSummary(response: WhereUsedResponseDto) {
    if (response.total === 0) {
      return nothing;
    }
    if (response.total === 1) {
      return html`<p>${this.localize.term("contentGuard_whereUsed_summaryOne")}</p>`;
    }
    return html`<p>
      ${this.localize.term("contentGuard_whereUsed_summary", response.total)}
    </p>`;
  }

  #renderEmpty() {
    return html`
      <umbfy-empty-state
        .title=${this.localize.term("contentGuard_whereUsed_emptyTitle")}
        .detail=${this.localize.term("contentGuard_whereUsed_emptyDetail")}
      ></umbfy-empty-state>
    `;
  }

  #renderItem(item: WhereUsedItemDto) {
    const propertyLabel = item.propertyName
      ? `${item.propertyName} (${item.propertyAlias})`
      : item.propertyAlias;
    const displayName = resolveEditorDisplayName(
      [item.sourceName, this.#stateLabel("Missing")],
      this.localize.term("contentGuard_displayName_thisItem"),
    );

    const reference = resolveReferenceLabel(item.dependencyPathDisplay);
    const meta = [
      {
        label: this.localize.term("contentGuard_whereUsed_dependencyType"),
        value: item.dependencyType,
      },
      {
        label: this.localize.term("contentGuard_whereUsed_property"),
        value: propertyLabel,
      },
    ];
    if (reference) {
      meta.push({
        label: this.localize.term("contentGuard_whereUsed_reference"),
        value: reference,
      });
    }
    if (item.culture) {
      meta.push({
        label: this.localize.term("contentGuard_whereUsed_culture"),
        value: item.culture,
      });
    }
    if (item.segment) {
      meta.push({
        label: this.localize.term("contentGuard_whereUsed_segment"),
        value: item.segment,
      });
    }

    return html`
      <umbfy-relationship-row
        .name=${displayName}
        .path=${""}
        .openLabel=${this.localize.term("contentGuard_whereUsed_open")}
        .canOpen=${item.canNavigate}
        .badges=${[
          {
            label: this.#stateLabel(item.publishedState),
            color: this.#stateColor(item.publishedState),
          },
        ]}
        .meta=${meta}
        @umbfy-open=${() => this.#openSource(item)}
      ></umbfy-relationship-row>
    `;
  }

  #renderPagination(response: WhereUsedResponseDto) {
    if (response.total <= PAGE_SIZE) {
      return nothing;
    }

    const from = response.skip + 1;
    const to = Math.min(response.skip + response.items.length, response.total);
    return html`
      <div class="pagination">
        <uui-button
          look="secondary"
          label=${this.localize.term("contentGuard_whereUsed_previous")}
          ?disabled=${response.skip === 0 || this._loading}
          @click=${() => this.#previous()}
          >${this.localize.term("contentGuard_whereUsed_previous")}</uui-button
        >
        <span
          >${this.localize.term(
            "contentGuard_whereUsed_pageStatus",
            from,
            to,
            response.total,
          )}</span
        >
        <uui-button
          look="secondary"
          label=${this.localize.term("contentGuard_whereUsed_next")}
          ?disabled=${response.skip + PAGE_SIZE >= response.total || this._loading}
          @click=${() => this.#next()}
          >${this.localize.term("contentGuard_whereUsed_next")}</uui-button
        >
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }


    h2 {
      margin: 0;
    }

    .warning {
      border-left: 3px solid var(--uui-color-warning);
    }

    .list {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .pagination {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
    }
  `;
}

export default ContentGuardWhereUsedElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-where-used": ContentGuardWhereUsedElement;
  }
}
