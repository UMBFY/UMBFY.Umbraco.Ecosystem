import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubFeedbackList,
  fetchHubPackageDiagnostics,
  fetchHubSupportOptions,
  submitHubFeedback,
  type HubDiagnosticsSnapshotDto,
  type HubFeedbackDto,
  type HubFeedbackSubmitRequest,
  type HubFeedbackType,
  type HubSupportOptionsDto,
} from "../api/hub.api.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";

type SupportView = "home" | "form" | "submissions";

@customElement("umbfy-hub-support")
export class UmbfyHubSupportElement extends UmbLitElement {
  @state()
  private _view: SupportView = "home";

  @state()
  private _formType: HubFeedbackType = "Bug";

  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _forbidden = false;

  @state()
  private _options?: HubSupportOptionsDto;

  @state()
  private _packageId = "";

  @state()
  private _title = "";

  @state()
  private _description = "";

  @state()
  private _stepsToReproduce = "";

  @state()
  private _expectedBehavior = "";

  @state()
  private _actualBehavior = "";

  @state()
  private _severity = "Medium";

  @state()
  private _category = "Other";

  @state()
  private _documentationUrl = "";

  @state()
  private _suggestedCorrection = "";

  @state()
  private _problemUseCase = "";

  @state()
  private _proposedImprovement = "";

  @state()
  private _expectedBenefit = "";

  @state()
  private _includeDiagnostics = false;

  @state()
  private _sendToUmbfy = false;

  @state()
  private _contactEmail = "";

  @state()
  private _diagnosticsPreview?: HubDiagnosticsSnapshotDto;

  @state()
  private _diagnosticsLoading = false;

  @state()
  private _saving = false;

  @state()
  private _formError?: string;

  @state()
  private _successMessage?: string;

  @state()
  private _fieldErrors: Record<string, string> = {};

  @state()
  private _submissions: HubFeedbackDto[] = [];

  @state()
  private _submissionsLoading = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    this.addEventListener("umbfy-support-open", this.#onSupportOpen as EventListener);
    window.addEventListener("umbfy-support-open", this.#onSupportOpen as EventListener);
    void this.#loadOptions();
  }

  override disconnectedCallback(): void {
    this.removeEventListener("umbfy-support-open", this.#onSupportOpen as EventListener);
    window.removeEventListener("umbfy-support-open", this.#onSupportOpen as EventListener);
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  #onSupportOpen = (event: Event): void => {
    const detail = (event as CustomEvent<{ type?: HubFeedbackType; packageId?: string }>).detail;
    if (!detail) {
      return;
    }

    this._formType = detail.type ?? "Bug";
    this._packageId = detail.packageId ?? "";
    this._view = "form";
    this._successMessage = undefined;
    this._formError = undefined;
    this._fieldErrors = {};
    this._diagnosticsPreview = undefined;
    this._includeDiagnostics = false;
  };

  async #loadOptions(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    this._forbidden = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      this._options = await fetchHubSupportOptions(
        async () => auth.getOpenApiConfiguration(),
        this.#abort.signal,
      );
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      const status = (error as Error & { status?: number }).status;
      this._forbidden = status === 403;
      this._error = status !== 403;
      this._options = undefined;
    } finally {
      this._loading = false;
    }
  }

  override render() {
    return html`
      <div class="page">
        <umbfy-hub-header
          title=${this.localize.term("umbfyHub_navSupport")}
          subtitle=${this.localize.term("umbfyHub_supportSubtitle")}
        ></umbfy-hub-header>

        ${this._loading
          ? html`<p role="status">${this.localize.term("umbfyHub_loading")}</p>`
          : nothing}
        ${this._forbidden
          ? html`<uui-box><p role="alert">${this.localize.term("umbfyHub_forbiddenSupport")}</p></uui-box>`
          : nothing}
        ${this._error
          ? html`<uui-box><p role="alert">${this.localize.term("umbfyHub_loadError")}</p></uui-box>`
          : nothing}

        ${!this._loading && !this._error && !this._forbidden
          ? this._view === "home"
            ? this.#renderHome()
            : this._view === "form"
              ? this.#renderForm()
              : this.#renderSubmissions()
          : nothing}

        <umbfy-hub-footer></umbfy-hub-footer>
      </div>
    `;
  }

  #renderHome() {
    const canSubmit = this._options?.canSubmitFeedback ?? false;
    const canView = this._options?.canViewSubmissions ?? false;
    const cards: Array<{ icon: string; title: string; detail: string; enabled: boolean; run: () => void }> = [
      { icon: "icon-bug", title: this.localize.term("umbfyHub_reportIssue"), detail: this.localize.term("umbfyHub_supportReportDetail"), enabled: canSubmit, run: () => this.#openForm("Bug") },
      { icon: "icon-wand", title: this.localize.term("umbfyHub_requestFeature"), detail: this.localize.term("umbfyHub_supportFeatureDetail"), enabled: canSubmit, run: () => this.#openForm("FeatureRequest") },
      { icon: "icon-chat", title: this.localize.term("umbfyHub_sendFeedback"), detail: this.localize.term("umbfyHub_supportFeedbackDetail"), enabled: canSubmit, run: () => this.#openForm("GeneralFeedback") },
      { icon: "icon-list", title: this.localize.term("umbfyHub_mySubmissions"), detail: this.localize.term("umbfyHub_supportSubmissionsDetail"), enabled: canView, run: () => void this.#openSubmissions() },
    ];
    return html`
      <ul class="cards" aria-label=${this.localize.term("umbfyHub_navSupport")}>
        ${cards.map(
          (c) => html`<li>
            <button type="button" class="card" ?disabled=${!c.enabled} @click=${c.run}>
              <uui-icon name=${c.icon} aria-hidden="true"></uui-icon>
              <span class="card__title">${c.title}</span>
              <span class="card__detail">${c.detail}</span>
            </button>
          </li>`,
        )}
      </ul>
      ${!canSubmit ? html`<p class="hint">${this.localize.term("umbfyHub_forbiddenSupport")}</p>` : nothing}
    `;
  }

  #openForm(type: HubFeedbackType): void {
    this._formType = type;
    this._view = "form";
    this._successMessage = undefined;
    this._formError = undefined;
    this._fieldErrors = {};
    this._diagnosticsPreview = undefined;
    this._includeDiagnostics = false;
  }

  async #openSubmissions(): Promise<void> {
    this._view = "submissions";
    this._submissionsLoading = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const list = await fetchHubFeedbackList(async () => auth.getOpenApiConfiguration(), {
        skip: 0,
        take: 50,
      });
      this._submissions = list.items;
    } catch {
      this._submissions = [];
      this._formError = this.localize.term("umbfyHub_loadError");
    } finally {
      this._submissionsLoading = false;
    }
  }

  #renderForm() {
    const packages = this._options?.packages ?? [];
    return html`
      <div class="form-wrap">
        <uui-button
          look="secondary"
          label=${this.localize.term("umbfyHub_backToSupport")}
          @click=${() => {
            this._view = "home";
          }}
        >
          ${this.localize.term("umbfyHub_backToSupport")}
        </uui-button>

        <h2>${this.#formHeading()}</h2>

        ${this._successMessage
          ? html`<p class="success" role="status">${this._successMessage}</p>`
          : nothing}
        ${this._formError ? html`<p class="error" role="alert">${this._formError}</p>` : nothing}

        <form class="form" @submit=${(event: Event) => void this.#onSubmit(event)}>
          <label>
            <span>${this.localize.term("umbfyHub_feedbackType")}</span>
            <select
              .value=${this._formType}
              @change=${(event: Event) => {
                this._formType = (event.target as HTMLSelectElement).value as HubFeedbackType;
              }}
            >
              ${(this._options?.feedbackTypes ?? []).map(
                (type) => html`<option value=${type}>${type}</option>`,
              )}
            </select>
          </label>

          <label>
            <span>${this.localize.term("umbfyHub_packageOptional")}</span>
            <select
              .value=${this._packageId}
              @change=${(event: Event) => {
                this._packageId = (event.target as HTMLSelectElement).value;
                this._diagnosticsPreview = undefined;
              }}
            >
              <option value="">${this.localize.term("umbfyHub_anyPackage")}</option>
              ${packages.map(
                (pkg) => html`<option value=${pkg.packageId}>${pkg.name}</option>`,
              )}
            </select>
          </label>

          ${this.#field("title", this.localize.term("umbfyHub_titleLabel"), this._title, (v) => {
            this._title = v;
          })}
          ${this.#textarea(
            "description",
            this.localize.term("umbfyHub_descriptionLabel"),
            this._description,
            (v) => {
              this._description = v;
            },
          )}

          ${this._formType === "Bug"
            ? html`
                ${this.#textarea(
                  "steps",
                  this.localize.term("umbfyHub_stepsToReproduce"),
                  this._stepsToReproduce,
                  (v) => {
                    this._stepsToReproduce = v;
                  },
                )}
                ${this.#textarea(
                  "expected",
                  this.localize.term("umbfyHub_expectedBehavior"),
                  this._expectedBehavior,
                  (v) => {
                    this._expectedBehavior = v;
                  },
                )}
                ${this.#textarea(
                  "actual",
                  this.localize.term("umbfyHub_actualBehavior"),
                  this._actualBehavior,
                  (v) => {
                    this._actualBehavior = v;
                  },
                )}
                <label>
                  <span>${this.localize.term("umbfyHub_severityLabel")}</span>
                  <select
                    .value=${this._severity}
                    @change=${(event: Event) => {
                      this._severity = (event.target as HTMLSelectElement).value;
                    }}
                  >
                    ${(this._options?.severities ?? []).map(
                      (severity) => html`<option value=${severity}>${severity}</option>`,
                    )}
                  </select>
                  ${this._fieldErrors.severity
                    ? html`<span class="field-error">${this._fieldErrors.severity}</span>`
                    : nothing}
                </label>
              `
            : nothing}

          ${this._formType === "FeatureRequest"
            ? html`
                ${this.#textarea(
                  "problem",
                  this.localize.term("umbfyHub_problemUseCase"),
                  this._problemUseCase,
                  (v) => {
                    this._problemUseCase = v;
                  },
                )}
                ${this.#textarea(
                  "proposed",
                  this.localize.term("umbfyHub_proposedImprovement"),
                  this._proposedImprovement,
                  (v) => {
                    this._proposedImprovement = v;
                  },
                )}
                ${this.#textarea(
                  "benefit",
                  this.localize.term("umbfyHub_expectedBenefit"),
                  this._expectedBenefit,
                  (v) => {
                    this._expectedBenefit = v;
                  },
                )}
              `
            : nothing}

          ${this._formType === "DocumentationIssue"
            ? html`
                ${this.#field(
                  "docsUrl",
                  this.localize.term("umbfyHub_documentationUrl"),
                  this._documentationUrl,
                  (v) => {
                    this._documentationUrl = v;
                  },
                )}
                ${this.#textarea(
                  "suggested",
                  this.localize.term("umbfyHub_suggestedCorrection"),
                  this._suggestedCorrection,
                  (v) => {
                    this._suggestedCorrection = v;
                  },
                )}
              `
            : nothing}

          ${this._formType === "GeneralFeedback"
            ? html`
                <label>
                  <span>${this.localize.term("umbfyHub_categoryLabel")}</span>
                  <select
                    .value=${this._category}
                    @change=${(event: Event) => {
                      this._category = (event.target as HTMLSelectElement).value;
                    }}
                  >
                    ${(this._options?.categories ?? []).map(
                      (category) => html`<option value=${category}>${category}</option>`,
                    )}
                  </select>
                </label>
              `
            : nothing}

          ${this._options?.canIncludeDiagnostics
            ? html`
                <label class="checkbox">
                  <input
                    type="checkbox"
                    .checked=${this._includeDiagnostics}
                    @change=${(event: Event) => {
                      this._includeDiagnostics = (event.target as HTMLInputElement).checked;
                      if (!this._includeDiagnostics) {
                        this._diagnosticsPreview = undefined;
                      }
                    }}
                  />
                  <span>${this.localize.term("umbfyHub_includeDiagnostics")}</span>
                </label>
                ${this._includeDiagnostics
                  ? html`
                      <p class="hint">${this.localize.term("umbfyHub_diagnosticsConfirm")}</p>
                      <uui-button
                        look="secondary"
                        label=${this.localize.term("umbfyHub_loadDiagnostics")}
                        .disabled=${this._diagnosticsLoading || !this._packageId}
                        @click=${() => void this.#previewDiagnostics()}
                      >
                        ${this.localize.term("umbfyHub_loadDiagnostics")}
                      </uui-button>
                      ${this._diagnosticsPreview
                        ? html`
                            <div class="diagnostics" role="region" aria-label=${this.localize.term("umbfyHub_diagnosticsPreview")}>
                              <h3>${this.localize.term("umbfyHub_diagnosticsPreview")}</h3>
                              <p>${this._diagnosticsPreview.disclaimer}</p>
                              <dl>
                                ${this._diagnosticsPreview.entries.map(
                                  (entry) => html`
                                    <div>
                                      <dt>${entry.label}</dt>
                                      <dd>${entry.value}</dd>
                                    </div>
                                  `,
                                )}
                              </dl>
                            </div>
                          `
                        : nothing}
                    `
                  : nothing}
              `
            : nothing}

          ${this._options?.canSendToUmbfy
            ? html`
                <fieldset class="send-umbfy">
                  <legend>${this.localize.term("umbfyHub_sendToUmbfyTitle")}</legend>
                  <label class="checkbox">
                    <input
                      type="checkbox"
                      .checked=${this._sendToUmbfy}
                      @change=${(event: Event) => {
                        this._sendToUmbfy = (event.target as HTMLInputElement).checked;
                      }}
                    />
                    <span>${this.localize.term("umbfyHub_sendToUmbfy")}</span>
                  </label>
                  <p class="hint">${this.localize.term("umbfyHub_sendToUmbfyHint")}</p>
                  ${this._sendToUmbfy
                    ? html`<label>
                        <span>${this.localize.term("umbfyHub_contactEmail")}</span>
                        <uui-input
                          type="email"
                          autocomplete="email"
                          maxlength="254"
                          .value=${this._contactEmail}
                          @input=${(event: Event) => {
                            this._contactEmail = (event.target as HTMLInputElement).value;
                          }}
                        ></uui-input>
                        <span class="hint">${this.localize.term("umbfyHub_contactEmailHint")}</span>
                      </label>`
                    : nothing}
                </fieldset>
              `
            : nothing}

          <uui-button
            type="submit"
            look="primary"
            label=${this.localize.term("umbfyHub_submitFeedback")}
            .disabled=${this._saving}
          >
            ${this._saving
              ? this.localize.term("umbfyHub_submitting")
              : this.localize.term("umbfyHub_submitFeedback")}
          </uui-button>
        </form>
      </div>
    `;
  }

  #renderSubmissions() {
    return html`
      <div class="form-wrap">
        <uui-button
          look="secondary"
          label=${this.localize.term("umbfyHub_backToSupport")}
          @click=${() => {
            this._view = "home";
          }}
        >
          ${this.localize.term("umbfyHub_backToSupport")}
        </uui-button>
        <h2>${this.localize.term("umbfyHub_mySubmissions")}</h2>
        ${this._submissionsLoading
          ? html`<p role="status">${this.localize.term("umbfyHub_submissionsLoading")}</p>`
          : this._submissions.length === 0
            ? html`<p>${this.localize.term("umbfyHub_noSubmissions")}</p>`
            : html`
                <ul class="submissions">
                  ${this._submissions.map(
                    (item) => html`
                      <li>
                        <strong>${item.title}</strong>
                        <span>${item.type} · ${item.status}</span>
                        <span>${new Date(item.createdUtc).toLocaleString()}</span>
                      </li>
                    `,
                  )}
                </ul>
              `}
      </div>
    `;
  }

  #field(
    key: string,
    label: string,
    value: string,
    onInput: (value: string) => void,
  ) {
    return html`
      <label>
        <span>${label}</span>
        <uui-input
          .value=${value}
          @input=${(event: Event) => onInput((event.target as HTMLInputElement).value)}
        ></uui-input>
        ${this._fieldErrors[key]
          ? html`<span class="field-error">${this._fieldErrors[key]}</span>`
          : nothing}
      </label>
    `;
  }

  #textarea(
    key: string,
    label: string,
    value: string,
    onInput: (value: string) => void,
  ) {
    return html`
      <label>
        <span>${label}</span>
        <uui-textarea
          .value=${value}
          @input=${(event: Event) => onInput((event.target as HTMLTextAreaElement).value)}
        ></uui-textarea>
        ${this._fieldErrors[key]
          ? html`<span class="field-error">${this._fieldErrors[key]}</span>`
          : nothing}
      </label>
    `;
  }

  #formHeading(): string {
    switch (this._formType) {
      case "Bug":
        return this.localize.term("umbfyHub_reportIssue");
      case "FeatureRequest":
        return this.localize.term("umbfyHub_requestFeature");
      case "DocumentationIssue":
        return this.localize.term("umbfyHub_sendFeedback");
      default:
        return this.localize.term("umbfyHub_sendFeedback");
    }
  }

  async #previewDiagnostics(): Promise<void> {
    if (!this._packageId) {
      return;
    }

    this._diagnosticsLoading = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      this._diagnosticsPreview = await fetchHubPackageDiagnostics(
        async () => auth.getOpenApiConfiguration(),
        this._packageId,
      );
    } catch {
      this._diagnosticsPreview = undefined;
      this._formError = this.localize.term("umbfyHub_loadError");
    } finally {
      this._diagnosticsLoading = false;
    }
  }

  #validateClient(): boolean {
    const errors: Record<string, string> = {};
    const required = this.localize.term("umbfyHub_validationRequired");
    if (!this._title.trim()) errors.title = required;
    if (!this._description.trim()) errors.description = required;
    if (this._formType === "Bug") {
      if (!this._stepsToReproduce.trim()) errors.steps = required;
      if (!this._severity) errors.severity = required;
    }
    if (this._formType === "FeatureRequest") {
      if (!this._problemUseCase.trim()) errors.problem = required;
      if (!this._proposedImprovement.trim()) errors.proposed = required;
    }
    if (this._formType === "DocumentationIssue") {
      if (!this._documentationUrl.trim()) errors.docsUrl = required;
    }
    this._fieldErrors = errors;
    return Object.keys(errors).length === 0;
  }

  async #onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    this._formError = undefined;
    this._successMessage = undefined;
    if (!this.#validateClient()) {
      return;
    }

    this._saving = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const request: HubFeedbackSubmitRequest = {
        type: this._formType,
        packageId: this._packageId || null,
        title: this._title.trim(),
        description: this._description.trim(),
        stepsToReproduce: this._stepsToReproduce.trim() || null,
        expectedBehavior: this._expectedBehavior.trim() || null,
        actualBehavior: this._actualBehavior.trim() || null,
        severity: this._formType === "Bug" ? this._severity : null,
        category: this._formType === "GeneralFeedback" ? this._category : null,
        documentationUrl: this._documentationUrl.trim() || null,
        suggestedCorrection: this._suggestedCorrection.trim() || null,
        problemUseCase: this._problemUseCase.trim() || null,
        proposedImprovement: this._proposedImprovement.trim() || null,
        expectedBenefit: this._expectedBenefit.trim() || null,
        includeDiagnostics: this._includeDiagnostics,
        sendToUmbfy: Boolean(this._options?.canSendToUmbfy && this._sendToUmbfy),
        contactEmail: this._sendToUmbfy ? this._contactEmail.trim() || null : null,
      };

      const result = await submitHubFeedback(async () => auth.getOpenApiConfiguration(), request);
      this._successMessage =
        result.submissionMessage ||
        `${this.localize.term("umbfyHub_submitSuccess")} (${result.status})`;
      this._title = "";
      this._description = "";
      this._stepsToReproduce = "";
      this._expectedBehavior = "";
      this._actualBehavior = "";
      this._problemUseCase = "";
      this._proposedImprovement = "";
      this._expectedBenefit = "";
      this._documentationUrl = "";
      this._suggestedCorrection = "";
      this._includeDiagnostics = false;
      this._diagnosticsPreview = undefined;
      this._sendToUmbfy = false;
      this._contactEmail = "";
    } catch (error) {
      const status = (error as Error & { status?: number }).status;
      this._formError =
        status === 400
          ? this.localize.term("umbfyHub_submitError")
          : this.localize.term("umbfyHub_submitError");
    } finally {
      this._saving = false;
    }
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-6);
      min-height: 100%;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
    }

    .form-wrap {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      max-width: 42rem;
    }

    .form {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }

    label {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    label.checkbox {
      flex-direction: row;
      align-items: center;
      gap: var(--uui-size-space-3);
    }

    select,
    uui-input,
    uui-textarea {
      width: 100%;
    }

    .field-error,
    .error {
      color: var(--uui-color-danger);
    }

    .success {
      color: var(--uui-color-positive);
    }

    .hint {
      margin: 0;
      color: var(--uui-color-text-alt);
    }

    .diagnostics {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
    }

    .diagnostics dl {
      display: grid;
      gap: var(--uui-size-space-2);
      margin: 0;
    }

    .diagnostics dt {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .diagnostics dd {
      margin: 0;
    }

    .submissions {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .submissions li {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-3) 0;
      border-bottom: 1px solid var(--uui-color-border);
    }

    .cards {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr));
      gap: var(--uui-size-space-4);
      max-width: 1100px;
    }

    .card {
      all: unset;
      box-sizing: border-box;
      display: grid;
      align-content: start;
      gap: var(--uui-size-space-2);
      width: 100%;
      height: 100%;
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      cursor: pointer;
    }

    .card uui-icon {
      font-size: 1.5rem;
      color: var(--uui-color-interactive);
    }

    .card:hover:not([disabled]) {
      border-color: var(--uui-color-interactive);
    }

    .card:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 2px;
    }

    .card[disabled] {
      cursor: not-allowed;
      opacity: 0.55;
    }

    .card__title {
      font-weight: 650;
    }

    .card__detail {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      line-height: 1.4;
    }

    .send-umbfy {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }

    .send-umbfy legend {
      font-weight: 600;
      padding: 0 var(--uui-size-space-2);
    }
  `;
}

export default UmbfyHubSupportElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-support": UmbfyHubSupportElement;
  }
}
