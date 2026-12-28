import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import {
  fetchContentHealthItem,
  type ContentAssessmentScope,
  type ContentHealthAssessment,
} from "../api/content-studio-health.api.js";
import {
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import "./content-studio-health-detail.element.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

/** Document workspace view: read-only health and SEO assessment of the content being edited. */
@customElement("umbfy-content-studio-workspace")
export class ContentStudioWorkspaceElement extends UmbLitElement {
  /** The language to check; empty for a page without languages. */
  @property({ attribute: false })
  culture = "";

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _notFound = false;

  @state()
  private _scope: ContentAssessmentScope = "draft";

  @state()
  private _assessment?: ContentHealthAssessment;

  /** `null` until the workspace context has reported; `undefined` for an entity without a key yet. */
  #unique: string | undefined | null = null;
  #abort?: AbortController;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      if (!workspace) return;
      this.observe(workspace.unique, (unique) => {
        const next = unique ? String(unique) : undefined;
        if (next === this.#unique) return;
        this.#unique = next;
        void this.#load();
      });
    });
  }

  protected override updated(changed: PropertyValues<this>): void {
    // The first load waits for the key of the page; later ones follow the language.
    if (changed.has("culture") && this.#unique !== null) void this.#load();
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

  async #load(): Promise<void> {
    this.#abort?.abort();
    if (this.#unique === null) return;
    if (!this.#unique) {
      this._assessment = undefined;
      this._notFound = true;
      this._loading = false;
      return;
    }

    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;
    this._notFound = false;

    try {
      this._assessment = await fetchContentHealthItem(
        () => this.#authConfig(),
        this.#unique,
        { assessmentScope: this._scope, culture: this.culture || undefined },
        abort.signal,
      );
    } catch (error) {
      if (abort.signal.aborted) return;
      this._assessment = undefined;
      if (error instanceof ContentStudioRequestError && error.status === 404) {
        this._notFound = true;
      } else {
        this._error = requestErrorKind(error);
      }
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  #setScope(scope: ContentAssessmentScope): void {
    if (scope === this._scope) return;
    this._scope = scope;
    void this.#load();
  }

  override render() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_healthWorkspaceTitle")}>
        <div class="toolbar">
          <div class="scope" role="group" aria-label=${this.localize.term("contentStudio_healthScope")}>
            ${this.#scopeButton("draft", "contentStudio_healthScopeDraft")}
            ${this.#scopeButton("published", "contentStudio_healthScopePublished")}
          </div>
          <uui-button look="secondary" ?disabled=${this._loading} @click=${() => void this.#load()}>
            ${this.localize.term("contentStudio_healthWorkspaceReassess")}
          </uui-button>
        </div>
        <p class="meta">${this.localize.term("contentStudio_healthWorkspaceNotice")}</p>
        ${this.#renderBody()}
      </uui-box>
    `;
  }

  #scopeButton(scope: ContentAssessmentScope, termKey: string) {
    const selected = this._scope === scope;
    return html`<uui-button
      look=${selected ? "primary" : "secondary"}
      aria-pressed=${selected ? "true" : "false"}
      @click=${() => this.#setScope(scope)}
      >${this.localize.term(termKey)}</uui-button
    >`;
  }

  #renderBody() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_statusLoading")}</span>
      </div>`;
    }

    if (this._error) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        ${this._error === "failed"
          ? html`<uui-button look="secondary" @click=${() => void this.#load()}>
              ${this.localize.term("contentStudio_statusRetry")}
            </uui-button>`
          : nothing}
      </div>`;
    }

    if (this._notFound || !this._assessment) {
      return html`<p class="meta" role="status">${this.localize.term("contentStudio_healthWorkspaceNotFound")}</p>`;
    }

    return html`<umbfy-content-studio-health-detail
      .assessment=${this._assessment}
    ></umbfy-content-studio-health-detail>`;
  }

  static override styles = [
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }

      .toolbar {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        align-items: center;
        justify-content: space-between;
      }

      .scope {
        display: flex;
        gap: var(--uui-size-space-2);
      }

      .meta {
        color: var(--uui-color-text-alt);
        margin: var(--uui-size-space-4) 0;
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
      }
    `,
  ];
}

export default ContentStudioWorkspaceElement;
export { ContentStudioWorkspaceElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-workspace": ContentStudioWorkspaceElement;
  }
}
