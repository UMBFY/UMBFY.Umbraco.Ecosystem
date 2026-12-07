import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubConfiguration,
  fetchHubRating,
  saveHubConfiguration,
  saveHubRating,
  type HubConfigurationDetailDto,
  type HubConfigurationFieldDto,
  type HubPackageDto,
  type HubRatingDto,
} from "../api/hub.api.js";
import { formatChecked, packageInitials, packageLicence, packageStatus, packageUpdate } from "../api/dashboard.js";

type DetailTab = "overview" | "configuration" | "health" | "documentation" | "support";

@customElement("umbfy-hub-package-detail")
export class UmbfyHubPackageDetailElement extends UmbLitElement {
  @property({ attribute: false })
  package?: HubPackageDto;

  @state()
  private _tab: DetailTab = "overview";

  @state()
  private _configLoading = false;

  @state()
  private _configError = false;

  @state()
  private _saving = false;

  @state()
  private _saveError?: string;

  @state()
  private _config?: HubConfigurationDetailDto;

  @state()
  private _draft: Record<string, unknown> = {};

  @state()
  private _rating?: HubRatingDto;

  @state()
  private _ratingStars = 0;

  @state()
  private _ratingComment = "";

  @state()
  private _ratingSaving = false;

  @state()
  private _ratingMessage?: string;

  @state()
  private _ratingError?: string;

  #abort?: AbortController;

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  get #hasConfigurationCapability(): boolean {
    return (this.package?.capabilities ?? []).some(
      (cap) => cap.toLowerCase() === "configuration",
    );
  }

  override render() {
    const pkg = this.package;
    if (!pkg) {
      return nothing;
    }

    return html`
      <section class="detail" aria-labelledby="hub-detail-title">
        <div class="toolbar">
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_backToPackages")}
            @click=${() => this.#back()}
          >
            ${this.localize.term("umbfyHub_backToPackages")}
          </uui-button>
        </div>

        <header class="header">
          ${pkg.icon
            ? html`<img class="icon" src=${pkg.icon} alt="" width="48" height="48" decoding="async" />`
            : html`<span class="icon icon--initials" aria-hidden="true">${packageInitials(pkg.name)}</span>`}
          <div>
            <h2 id="hub-detail-title">${pkg.name}</h2>
            <p>${pkg.description}</p>
          </div>
        </header>

        <div class="tabs" role="tablist" aria-label=${pkg.name}>
          ${this.#tabButton("overview", "umbfyHub_overviewTab")}
          ${this.#hasConfigurationCapability
            ? this.#tabButton("configuration", "umbfyHub_configurationTab")
            : nothing}
          ${this.#tabButton("health", "umbfyHub_healthTab")}
          ${this.#tabButton("documentation", "umbfyHub_documentationTab")}
          ${this.#tabButton("support", "umbfyHub_supportTab")}
        </div>

        <div class="panel" role="tabpanel">
          ${this._tab === "overview" ? this.#renderOverview(pkg) : nothing}
          ${this._tab === "configuration" ? this.#renderConfiguration() : nothing}
          ${this._tab === "health"
            ? html`<p>${this.localize.term("umbfyHub_healthUnavailable")}</p>`
            : nothing}
          ${this._tab === "documentation" ? this.#renderDocs(pkg) : nothing}
          ${this._tab === "support" ? this.#renderSupport(pkg) : nothing}
        </div>
      </section>
    `;
  }

  #tabButton(tab: DetailTab, labelKey: string) {
    const selected = this._tab === tab;
    return html`
      <uui-button
        role="tab"
        look=${selected ? "primary" : "secondary"}
        aria-selected=${selected ? "true" : "false"}
        label=${this.localize.term(labelKey)}
        @click=${() => {
          this._tab = tab;
          if (tab === "configuration") {
            void this.#loadConfiguration();
          }
          if (tab === "support") {
            void this.#loadRating();
          }
        }}
      >
        ${this.localize.term(labelKey)}
      </uui-button>
    `;
  }

  async #loadConfiguration(): Promise<void> {
    if (!this.package || !this.#hasConfigurationCapability) {
      return;
    }

    this.#abort?.abort();
    this.#abort = new AbortController();
    this._configLoading = true;
    this._configError = false;
    this._saveError = undefined;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const detail = await fetchHubConfiguration(
        async () => auth.getOpenApiConfiguration(),
        this.package.id,
        this.#abort.signal,
      );
      this._config = detail;
      this._draft = { ...detail.values };
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._configError = true;
      this._config = undefined;
    } finally {
      this._configLoading = false;
    }
  }

  async #loadRating(): Promise<void> {
    if (!this.package) {
      return;
    }

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const rating = await fetchHubRating(async () => auth.getOpenApiConfiguration(), this.package.id);
      this._rating = rating;
      this._ratingStars = rating.notRated ? 0 : (rating.stars ?? 0);
      this._ratingComment = rating.comment ?? "";
      this._ratingError = undefined;
    } catch (error) {
      const status = (error as Error & { status?: number }).status;
      this._ratingError =
        status === 403
          ? this.localize.term("umbfyHub_forbiddenSupport")
          : this.localize.term("umbfyHub_loadError");
      this._rating = undefined;
    }
  }

  async #saveRating(): Promise<void> {
    if (!this.package || this._ratingStars < 1 || this._ratingStars > 5) {
      return;
    }

    this._ratingSaving = true;
    this._ratingMessage = undefined;
    this._ratingError = undefined;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const rating = await saveHubRating(
        async () => auth.getOpenApiConfiguration(),
        this.package.id,
        this._ratingStars,
        this._ratingComment.trim() || null,
      );
      this._rating = rating;
      this._ratingMessage = rating.submissionMessage || this.localize.term("umbfyHub_ratingSaved");
    } catch {
      this._ratingError = this.localize.term("umbfyHub_ratingSaveError");
    } finally {
      this._ratingSaving = false;
    }
  }

  #openSupport(type: "Bug" | "FeatureRequest" | "GeneralFeedback"): void {
    if (!this.package) {
      return;
    }

    window.dispatchEvent(
      new CustomEvent("umbfy-support-open", {
        detail: { type, packageId: this.package.id },
      }),
    );

    const path = window.location.pathname;
    const next = path.includes("/view/")
      ? path.replace(/\/view\/[^/]+/, "/view/support")
      : path;
    if (next !== path) {
      history.pushState({}, "", next);
      window.dispatchEvent(new PopStateEvent("popstate"));
    }
  }

  async #save(): Promise<void> {
    if (!this.package || !this._config?.canConfigure) {
      return;
    }

    this._saving = true;
    this._saveError = undefined;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const detail = await saveHubConfiguration(
        async () => auth.getOpenApiConfiguration(),
        this.package.id,
        this._draft,
      );
      this._config = detail;
      this._draft = { ...detail.values };
    } catch {
      this._saveError = this.localize.term("umbfyHub_configSaveError");
    } finally {
      this._saving = false;
    }
  }

  #renderSupport(pkg: HubPackageDto) {
    return html`
      <div class="support">
        <div class="support-actions">
          <uui-button
            look="primary"
            label=${this.localize.term("umbfyHub_reportIssue")}
            @click=${() => this.#openSupport("Bug")}
          >
            ${this.localize.term("umbfyHub_reportIssue")}
          </uui-button>
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_requestFeature")}
            @click=${() => this.#openSupport("FeatureRequest")}
          >
            ${this.localize.term("umbfyHub_requestFeature")}
          </uui-button>
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_sendFeedback")}
            @click=${() => this.#openSupport("GeneralFeedback")}
          >
            ${this.localize.term("umbfyHub_sendFeedback")}
          </uui-button>
        </div>

        <section class="rating" aria-labelledby="hub-rating-title">
          <h3 id="hub-rating-title">${this.localize.term("umbfyHub_ratePackage")}</h3>
          ${this._ratingError
            ? html`<p role="alert">${this._ratingError}</p>`
            : html`
                <p>
                  ${this._rating?.notRated
                    ? this.localize.term("umbfyHub_notRated")
                    : this.localize.term("umbfyHub_yourRating")}
                </p>
                <div
                  class="stars"
                  role="radiogroup"
                  aria-label=${this.localize.term("umbfyHub_starsLabel")}
                >
                  ${[1, 2, 3, 4, 5].map(
                    (star) => html`
                      <button
                        type="button"
                        class="star ${this._ratingStars >= star ? "selected" : ""}"
                        role="radio"
                        aria-checked=${this._ratingStars === star ? "true" : "false"}
                        aria-label=${`${star}`}
                        @click=${() => {
                          this._ratingStars = star;
                        }}
                        @keydown=${(event: KeyboardEvent) => {
                          if (event.key === "ArrowRight" || event.key === "ArrowUp") {
                            event.preventDefault();
                            this._ratingStars = Math.min(5, (this._ratingStars || 1) + 1);
                          }
                          if (event.key === "ArrowLeft" || event.key === "ArrowDown") {
                            event.preventDefault();
                            this._ratingStars = Math.max(1, (this._ratingStars || 1) - 1);
                          }
                        }}
                      >
                        ${star}★
                      </button>
                    `,
                  )}
                </div>
                <label class="field">
                  <span>${this.localize.term("umbfyHub_ratingComment")}</span>
                  <uui-textarea
                    .value=${this._ratingComment}
                    @input=${(event: Event) => {
                      this._ratingComment = (event.target as HTMLTextAreaElement).value;
                    }}
                  ></uui-textarea>
                </label>
                ${this._ratingMessage
                  ? html`<p class="success" role="status">${this._ratingMessage}</p>`
                  : nothing}
                <uui-button
                  look="primary"
                  label=${this.localize.term("umbfyHub_ratePackage")}
                  .disabled=${this._ratingSaving || this._ratingStars < 1}
                  @click=${() => void this.#saveRating()}
                >
                  ${this.localize.term("umbfyHub_ratePackage")}
                </uui-button>
              `}
        </section>
        ${pkg.documentationUrl
          ? html`
              <p>
                <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
                  ${this.localize.term("umbfyHub_openDocs")}
                </a>
              </p>
            `
          : nothing}
      </div>
    `;
  }

  #renderConfiguration() {
    if (!this.#hasConfigurationCapability) {
      return html`<p>${this.localize.term("umbfyHub_configUnavailable")}</p>`;
    }

    if (this._configLoading) {
      return html`<p role="status">${this.localize.term("umbfyHub_loading")}</p>`;
    }

    if (this._configError || !this._config) {
      return html`<p role="alert">${this.localize.term("umbfyHub_loadError")}</p>`;
    }

    const detail = this._config;
    return html`
      <div class="config">
        ${detail.categories.map(
          (category) => html`
            <section>
              <h3>${category.name}</h3>
              ${category.description ? html`<p>${category.description}</p>` : nothing}
              <div class="fields">
                ${category.fields.map((field) => this.#renderField(field))}
              </div>
            </section>
          `,
        )}
        ${this._saveError ? html`<p role="alert">${this._saveError}</p>` : nothing}
        ${detail.canConfigure
          ? html`
              <uui-button
                look="primary"
                label=${this.localize.term("umbfyHub_saveConfiguration")}
                .disabled=${this._saving}
                @click=${() => void this.#save()}
              >
                ${this.localize.term("umbfyHub_saveConfiguration")}
              </uui-button>
            `
          : html`<p>${this.localize.term("umbfyHub_configReadOnly")}</p>`}
      </div>
    `;
  }

  #renderField(field: HubConfigurationFieldDto) {
    const value = this._draft[field.key];
    const disabled = field.readOnly || !this._config?.canConfigure;
    const type = field.type.toLowerCase();

    if (type === "boolean") {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <uui-toggle
            .checked=${Boolean(value)}
            .disabled=${disabled}
            @change=${(event: Event) => {
              const target = event.target as HTMLInputElement & { checked?: boolean };
              this._draft = { ...this._draft, [field.key]: Boolean(target.checked) };
            }}
          ></uui-toggle>
        </label>
      `;
    }

    if (type === "select" && field.options?.length) {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <select
            .value=${String(value ?? "")}
            ?disabled=${disabled}
            @change=${(event: Event) => {
              const target = event.target as HTMLSelectElement;
              this._draft = { ...this._draft, [field.key]: target.value };
            }}
          >
            ${field.options.map(
              (option) => html`<option value=${option.value}>${option.label}</option>`,
            )}
          </select>
        </label>
      `;
    }

    if (type === "integer") {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <uui-input
            type="number"
            .value=${value == null ? "" : String(value)}
            .disabled=${disabled}
            @input=${(event: Event) => {
              const target = event.target as HTMLInputElement;
              const parsed = Number.parseInt(target.value, 10);
              this._draft = {
                ...this._draft,
                [field.key]: Number.isFinite(parsed) ? parsed : target.value,
              };
            }}
          ></uui-input>
        </label>
      `;
    }

    return html`
      <label class="field">
        <span>${field.label}</span>
        <uui-input
          type=${type === "secret" ? "password" : "text"}
          .value=${value == null ? "" : String(value)}
          .disabled=${disabled}
          placeholder=${field.sensitive ? this.localize.term("umbfyHub_secretPlaceholder") : ""}
          @input=${(event: Event) => {
            const target = event.target as HTMLInputElement;
            this._draft = { ...this._draft, [field.key]: target.value };
          }}
        ></uui-input>
      </label>
    `;
  }

  #renderOverview(pkg: HubPackageDto) {
    const status = packageStatus(pkg);
    const update = packageUpdate(pkg);
    const licence = packageLicence(pkg);
    const checked = formatChecked(pkg.updateLastCheckedUtc);
    return html`
      <dl class="facts">
        <div>
          <dt>${this.localize.term("umbfyHub_version")}</dt>
          <dd>${pkg.version}</dd>
        </div>
        <div>
          <dt>${this.localize.term("umbfyHub_status")}</dt>
          <dd><uui-tag look="secondary" color=${status.tone}>${status.label}</uui-tag></dd>
        </div>
        ${licence.label !== "—"
          ? html`<div>
              <dt>${this.localize.term("umbfyHub_licenceColumn")}</dt>
              <dd>${licence.label}</dd>
            </div>`
          : nothing}
        <div class="wide">
          <dt>${this.localize.term("umbfyHub_updatesColumn")}</dt>
          <dd>
            <strong>${update.label}</strong>
            ${pkg.latestCompatibleVersion && pkg.latestCompatibleVersion !== pkg.version
              ? html`<br /><span class="muted">Installed ${pkg.version} · latest compatible ${pkg.latestCompatibleVersion}</span>`
              : nothing}
            ${pkg.breakingChange ? html`<br />Major update: read the upgrade guide first.` : nothing}
            ${pkg.updateReason && update.label !== "Not checked" ? html`<br /><span class="muted">${pkg.updateReason}</span>` : nothing}
            ${pkg.releaseNotesSummary ? html`<br />${pkg.releaseNotesSummary}` : nothing}
            ${update.label === "Not checked"
              ? html`<br /><span class="muted">Updates are checked once your UMBFY account is connected.</span>`
              : checked
                ? html`<br /><span class="muted">${checked}</span>`
                : nothing}
          </dd>
        </div>
      </dl>
      ${pkg.documentationUrl
        ? html`
            <p>
              <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
                ${this.localize.term("umbfyHub_openDocs")}
              </a>
            </p>
          `
        : nothing}
      ${pkg.manageSubscriptionUrl
        ? html`
            <p>
              <a href=${pkg.manageSubscriptionUrl} target="_blank" rel="noopener noreferrer">
                ${pkg.licenseStatus
                  ? this.localize.term("umbfyHub_manageSubscription")
                  : this.localize.term("umbfyHub_licenseRequired")}
              </a>
            </p>
          `
        : nothing}
    `;
  }

  #renderDocs(pkg: HubPackageDto) {
    if (!pkg.documentationUrl) {
      return html`<p>${this.localize.term("umbfyHub_docsUnavailable")}</p>`;
    }

    return html`
      <p>
        <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
          ${this.localize.term("umbfyHub_openDocs")}
        </a>
      </p>
    `;
  }

  #back() {
    this.dispatchEvent(
      new CustomEvent("umbfy-package-back", {
        bubbles: true,
        composed: true,
      }),
    );
  }

  static override styles = css`
    :host {
      display: block;
    }

    .detail {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .header {
      display: flex;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }

    .header h2 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .header p {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 48rem;
    }

    .icon {
      width: 48px;
      height: 48px;
      border-radius: var(--uui-border-radius);
      object-fit: cover;
    }

    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: var(--uui-size-space-4);
      margin: 0;
    }

    .facts .wide {
      grid-column: 1 / -1;
    }

    .facts dt {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .facts dd {
      margin: var(--uui-size-space-1) 0 0;
      font-weight: 600;
    }

    .facts ul {
      margin: 0;
      padding-left: 1.1rem;
      font-weight: 500;
    }

    .config,
    .support {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }

    .support-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .stars {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .star {
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      cursor: pointer;
    }

    .star.selected {
      border-color: var(--uui-color-current);
      background: var(--uui-color-current);
    }

    .success {
      color: var(--uui-color-positive);
    }

    .config h3,
    .rating h3 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .fields {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    select {
      max-width: 24rem;
      padding: var(--uui-size-space-2);
    }

    @media (max-width: 720px) {
      .facts {
        grid-template-columns: 1fr;
      }
    }

    .icon--initials {
      display: grid;
      place-items: center;
      width: 48px;
      height: 48px;
      border-radius: 10px;
      font-size: 16px;
      font-weight: 700;
      color: var(--uui-color-interactive);
      background: var(--uui-color-surface-alt);
      border: 1px solid var(--uui-color-border);
      box-sizing: border-box;
      flex-shrink: 0;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-package-detail": UmbfyHubPackageDetailElement;
  }
}
