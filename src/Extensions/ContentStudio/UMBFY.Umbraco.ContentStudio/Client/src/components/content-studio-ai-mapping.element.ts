import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchAiMappingRun,
  fetchAiMappingStatus,
  startAiMapping,
  type AiMappingRun,
  type AiMappingStatus,
} from "../api/content-studio-mappings.api.js";
import { pollGenerationJobUntilTerminal } from "../api/job-polling.js";
import { isTerminalJobState } from "../api/content-studio-jobs.api.js";
import { semanticRoleLabel } from "./studio/semantic-role-labels.js";
import { ContentStudioRequestError, type ContentStudioAuthConfig } from "../api/content-studio-http.js";

/** One button that lets AI choose a field for every use that nobody decided. Hidden when there is nothing to choose. */
@customElement("umbfy-content-studio-ai-mapping")
export class ContentStudioAiMappingElement extends UmbLitElement {
  /** Only this page type. Leave it out for every page type. */
  @property({ attribute: false })
  typeKey?: string;

  /** The type is a block, so the question is what the block is good for. */
  @property({ type: Boolean })
  block = false;

  /** Changes when somebody maps a field by hand, so that the offer is looked up again. */
  @property({ type: Number, attribute: false })
  openRoles = 0;

  @state() private _status?: AiMappingStatus;
  @state() private _run?: AiMappingRun;
  @state() private _working = false;
  @state() private _failure?: string;

  #abort = new AbortController();

  override connectedCallback(): void {
    super.connectedCallback();
    if (this.#abort.signal.aborted) {
      this.#abort = new AbortController();
      if (this.hasUpdated) void this.#load();
    }
  }

  override disconnectedCallback(): void {
    this.#abort.abort();
    super.disconnectedCallback();
  }

  override updated(changed: PropertyValues): void {
    if (changed.has("typeKey") || changed.has("openRoles")) void this.#load();
  }

  async #auth(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #load(): Promise<void> {
    if (this._working) return;
    const signal = this.#abort.signal;
    try {
      this._status = await fetchAiMappingStatus(() => this.#auth(), this.typeKey, signal);
      if (this._status.runningJobId) await this.#follow(this._status.runningJobId, signal);
    } catch {
      // The offer is an extra. Choosing by hand works without it.
      if (!signal.aborted) this._status = undefined;
    }
  }

  async #start(): Promise<void> {
    const signal = this.#abort.signal;
    this._working = true;
    this._failure = undefined;
    this._run = undefined;
    try {
      const run = await startAiMapping(() => this.#auth(), this.typeKey, crypto.randomUUID(), signal);
      await this.#follow(run.jobId, signal);
    } catch (error) {
      if (signal.aborted) return;
      this._failure = error instanceof ContentStudioRequestError ? (error.validationMessage ?? "") : "";
    } finally {
      this._working = false;
    }
  }

  async #follow(jobId: string, signal: AbortSignal): Promise<void> {
    this._working = true;
    try {
      await pollGenerationJobUntilTerminal(() => this.#auth(), jobId, { signal, maxDelayMs: 5000, maxAttempts: 130 });
      this._run = await fetchAiMappingRun(() => this.#auth(), jobId, signal);
      if (this._run.state !== "Completed") return;
      this._status = await fetchAiMappingStatus(() => this.#auth(), this.typeKey, signal);
      this.dispatchEvent(new CustomEvent("mapped"));
    } finally {
      this._working = false;
    }
  }

  override render() {
    const status = this._status;
    if (!status) return nothing;
    if (status.openTypes === 0 && !this._run && !this._failure) return nothing;
    return html`<uui-box data-testid="cs-mappings-ai">
      <div class="row">
        <div class="text">
          <strong>${this.localize.term("contentStudio_mappingsAiTitle")}</strong>
          ${this._working ? this.#renderWorking() : this.#renderOffer(status)}
        </div>
        ${this._working || status.openTypes === 0
          ? nothing
          : status.reason
            ? html`<uui-button
                look="secondary"
                href="/umbraco/section/settings/dashboard/content-studio-ai"
                label=${this.localize.term("contentStudio_mappingsAiConnections")}
              ></uui-button>`
            : html`<uui-button
                look=${status.alreadyAsked ? "secondary" : "primary"}
                data-testid="cs-mappings-ai-start"
                label=${this.localize.term(status.alreadyAsked ? "contentStudio_mappingsAiAgain" : "contentStudio_mappingsAiStart")}
                @click=${() => void this.#start()}
              ></uui-button>`}
      </div>
    </uui-box>`;
  }

  #renderWorking() {
    return html`<p role="status">
      <uui-loader-circle aria-hidden="true"></uui-loader-circle>
      ${this.localize.term("contentStudio_mappingsAiWorking")}
    </p>`;
  }

  #renderOffer(status: AiMappingStatus) {
    return html`
      ${this.#renderResult()}
      ${this._run || this._failure !== undefined || status.openTypes === 0
        ? nothing
        : html`<p>
            ${this.localize.term(
              status.alreadyAsked
                ? "contentStudio_mappingsAiAsked"
                : this.block
                  ? "contentStudio_mappingsAiIntroBlock"
                  : this.typeKey
                  ? "contentStudio_mappingsAiIntroOne"
                  : "contentStudio_mappingsAiIntroAll",
            )}
          </p>`}
      ${status.reason
        ? html`<p>${status.reason}</p>`
        : status.connectionName
          ? html`<p class="meta">
              ${this.localize.term("contentStudio_mappingsAiSends", status.connectionName, status.connectionHost ?? "")}
            </p>`
          : nothing}
    `;
  }

  #renderResult() {
    if (this._failure !== undefined)
      return html`<p class="failed" role="alert">${this.localize.term("contentStudio_mappingsAiFailed", this._failure)}</p>`;
    const run = this._run;
    if (!run) return nothing;
    if (!isTerminalJobState(run.state))
      return html`<p role="status">${this.localize.term("contentStudio_mappingsAiStillWorking")}</p>`;
    if (run.state !== "Completed")
      return html`<p class="failed" role="alert">${this.localize.term("contentStudio_mappingsAiFailed", run.message ?? "")}</p>`;
    const chosen = run.types.reduce((sum, type) => sum + type.chosen.length, 0);
    return html`<p role="status">
        ${chosen === 0
          ? run.incomplete
            ? nothing
            : this.localize.term("contentStudio_mappingsAiNothing")
          : this.localize.term("contentStudio_mappingsAiChosen")}
        ${run.incomplete ? this.localize.term("contentStudio_mappingsAiIncomplete") : nothing}
      </p>
      ${chosen === 0
        ? nothing
        : html`<ul>
            ${run.types.map(
              (type) => html`<li>
                ${this.typeKey ? nothing : html`<strong>${type.contentTypeName}:</strong>`}
                ${type.chosen
                  .map((c) =>
                    // A block gets one purpose, so saying what was chosen is enough.
                    c.role === "componentPurpose"
                      ? c.propertyName
                      : `${c.propertyName} (${semanticRoleLabel((key) => this.localize.term(key), c.role)})`,
                  )
                  .join(", ")}
              </li>`,
            )}
          </ul>`}`;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .row {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-5);
      align-items: center;
      justify-content: space-between;
    }
    .text {
      flex: 1 1 24rem;
    }
    p {
      margin: var(--uui-size-space-2) 0 0;
    }
    ul {
      margin: var(--uui-size-space-2) 0 0;
      padding-left: var(--uui-size-space-5);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .failed {
      color: var(--uui-color-danger-standalone);
    }
  `;
}

export default ContentStudioAiMappingElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-mapping": ContentStudioAiMappingElement;
  }
}
