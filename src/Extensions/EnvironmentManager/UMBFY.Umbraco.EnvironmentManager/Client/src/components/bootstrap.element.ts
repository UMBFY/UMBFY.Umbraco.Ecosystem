import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import {
  createBootstrapPlan,
  previewBootstrap,
  type BootstrapPreviewDto,
} from "../api/bootstrap.api.js";
import type { PromotionPlanDto } from "../api/plans.api.js";

@customElement("umbfy-environment-manager-bootstrap")
export class UmbfyEnvironmentManagerBootstrapElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _sourceId = "";
  @state() private _targetId = "";
  @state() private _preview?: BootstrapPreviewDto;
  @state() private _plan?: PromotionPlanDto;
  @state() private _busy = false;
  @state() private _message = "";

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(
    run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>,
  ): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const envs = await this.#withAuth((getConfig) => fetchEnvironments(getConfig, this.#abort?.signal));
      this._envs = envs.items;
      if (envs.items.length >= 2) {
        this._sourceId = envs.items[0].id;
        this._targetId = envs.items[1].id;
      } else if (envs.items[0]) {
        this._sourceId = envs.items[0].id;
      }
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  async #preview(): Promise<void> {
    if (!this._sourceId || !this._targetId) {
      this._message = this.localize.term("environmentManager_bootstrapSelectBoth");
      return;
    }
    if (this._sourceId === this._targetId) {
      this._message = "Source and target must be different environments.";
      return;
    }
    this._busy = true;
    this._message = "";
    this._preview = undefined;
    this._plan = undefined;
    try {
      this._preview = await this.#withAuth((getConfig) =>
        previewBootstrap(getConfig, {
          sourceEnvironmentId: this._sourceId,
          targetEnvironmentId: this._targetId,
        }),
      );
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_bootstrapError");
    } finally {
      this._busy = false;
    }
  }

  async #generate(): Promise<void> {
    if (!this._sourceId || !this._targetId) {
      this._message = this.localize.term("environmentManager_bootstrapSelectBoth");
      return;
    }
    if (this._sourceId === this._targetId) {
      this._message = "Source and target must be different environments.";
      return;
    }
    this._busy = true;
    this._message = "";
    try {
      this._plan = await this.#withAuth((getConfig) =>
        createBootstrapPlan(getConfig, {
          sourceEnvironmentId: this._sourceId,
          targetEnvironmentId: this._targetId,
        }),
      );
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_bootstrapError");
    } finally {
      this._busy = false;
    }
  }

  #counts(map: Record<string, number>) {
    return Object.entries(map).map(([kind, count]) => html`<li>${kind}: ${count}</li>`);
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_bootstrapTitle")}</h1>
          <p>${this.localize.term("environmentManager_bootstrapSubtitle")}</p>
          <p class="muted">${this.localize.term("environmentManager_bootstrapLimitations")}</p>
        </header>

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsLoading")}</p>`
          : this._error
            ? html`<p class="error">${this.localize.term("environmentManager_environmentsError")}</p>`
            : html`
                <div class="form">
                  <label>
                    <span>${this.localize.term("environmentManager_bootstrapSource")}</span>
                    <select .value=${this._sourceId} @change=${(e: Event) => (this._sourceId = (e.target as HTMLSelectElement).value)}>
                      ${this._envs.map((e) => html`<option value=${e.id}>${e.name} (${e.type})</option>`)}
                    </select>
                  </label>
                  <label>
                    <span>${this.localize.term("environmentManager_bootstrapTarget")}</span>
                    <select .value=${this._targetId} @change=${(e: Event) => (this._targetId = (e.target as HTMLSelectElement).value)}>
                      ${this._envs.map((e) => html`<option value=${e.id}>${e.name} (${e.type})</option>`)}
                    </select>
                  </label>
                  ${this._sourceId && this._targetId && this._sourceId === this._targetId
                    ? html`<p class="error" role="alert">Source and target must be different environments.</p>`
                    : nothing}
                  <div class="actions">
                    <uui-button
                      look="secondary"
                      .disabled=${this._busy || this._sourceId === this._targetId}
                      label=${this._busy
                        ? this.localize.term("environmentManager_bootstrapPreviewing")
                        : this.localize.term("environmentManager_bootstrapPreview")}
                      @click=${() => this.#preview()}
                    ></uui-button>
                    <uui-button
                      look="primary"
                      .disabled=${this._busy || this._sourceId === this._targetId || (this._preview && !this._preview.isBootstrapCandidate)}
                      label=${this._busy
                        ? this.localize.term("environmentManager_bootstrapGenerating")
                        : this.localize.term("environmentManager_bootstrapGenerate")}
                      @click=${() => this.#generate()}
                    ></uui-button>
                  </div>
                </div>

                ${this._preview
                  ? html`
                      <section class="preview">
                        <h2>${this.localize.term("environmentManager_bootstrapReadiness")}: ${this._preview.readiness}</h2>
                        <p>
                          ${this.localize.term("environmentManager_bootstrapCandidate")}:
                          ${this._preview.isBootstrapCandidate
                            ? this.localize.term("environmentManager_yes")
                            : this.localize.term("environmentManager_no")}
                        </p>
                        <p>
                          ${this.localize.term("environmentManager_bootstrapSourceCount")}:
                          ${this._preview.sourceManagedItemCount} ·
                          ${this.localize.term("environmentManager_bootstrapTargetCount")}:
                          ${this._preview.targetManagedItemCount}
                        </p>
                        <div class="split">
                          <div>
                            <strong>Source ${this.localize.term("environmentManager_bootstrapCounts")}</strong>
                            <ul>
                              ${this.#counts(this._preview.sourceItemCountsByKind)}
                            </ul>
                          </div>
                          <div>
                            <strong>Target ${this.localize.term("environmentManager_bootstrapCounts")}</strong>
                            <ul>
                              ${this.#counts(this._preview.targetItemCountsByKind)}
                            </ul>
                          </div>
                        </div>
                        ${this._preview.blockingReasons.length
                          ? html`
                              <div>
                                <strong>${this.localize.term("environmentManager_bootstrapBlockers")}</strong>
                                <ul>
                                  ${this._preview.blockingReasons.map((r) => html`<li>${r}</li>`)}
                                </ul>
                              </div>
                            `
                          : nothing}
                        ${this._preview.warnings.length
                          ? html`
                              <div>
                                <strong>${this.localize.term("environmentManager_bootstrapWarnings")}</strong>
                                <ul>
                                  ${this._preview.warnings.map((r) => html`<li>${r}</li>`)}
                                </ul>
                              </div>
                            `
                          : nothing}
                        ${this._preview.unsupportedRequiredOperations.length
                          ? html`
                              <div>
                                <strong>${this.localize.term("environmentManager_bootstrapUnsupported")}</strong>
                                <ul>
                                  ${this._preview.unsupportedRequiredOperations.map((r) => html`<li>${r}</li>`)}
                                </ul>
                              </div>
                            `
                          : nothing}
                      </section>
                    `
                  : nothing}

                ${this._plan
                  ? html`
                      <section class="plan">
                        <strong>${this.localize.term("environmentManager_bootstrapPlanCreated")}</strong>
                        <p>
                          ${this.localize.term("environmentManager_bootstrapPlanId")}:
                          <code>${this._plan.id}</code>
                        </p>
                        <p>
                          ${this.localize.term("environmentManager_planStatus")}: ${this._plan.status} ·
                          ${this._plan.summary.totalSteps} steps
                        </p>
                        <p>${this.localize.term("environmentManager_bootstrapNextSteps")}</p>
                        <uui-button
                          look="primary"
                          href="section/environment-manager/view/compare"
                          label=${this.localize.term("environmentManager_bootstrapGoCompare")}
                        ></uui-button>
                      </section>
                    `
                  : nothing}

                ${this._message ? html`<p class="error">${this._message}</p>` : nothing}
              `}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 52rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    h1,
    h2 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    h2 {
      font-size: var(--uui-type-h5-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }
    .form,
    .preview,
    .plan {
      display: grid;
      gap: var(--uui-size-space-3);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .split {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--uui-size-space-4);
    }
    @media (max-width: 700px) {
      .split {
        grid-template-columns: 1fr;
      }
    }
    ul {
      margin: 0;
      padding-left: 1.2rem;
    }
    .plan {
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEnvironmentManagerBootstrapElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-bootstrap": UmbfyEnvironmentManagerBootstrapElement;
  }
}
