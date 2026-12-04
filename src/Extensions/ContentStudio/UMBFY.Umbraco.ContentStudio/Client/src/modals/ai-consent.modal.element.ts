import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchAiConsentPolicy,
  fetchAiConsents,
  grantAiConsent,
  revokeAiConsent,
  type AiConsentPolicyView,
  type AiConsentView,
} from "../api/content-studio-ai-connections.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import type { AiConsentModalData, AiConsentModalValue } from "./ai-consent.modal.token.js";

@customElement("umbfy-content-studio-ai-consent-modal")
export class ContentStudioAiConsentModalElement extends UmbModalBaseElement<
  AiConsentModalData,
  AiConsentModalValue
> {
  @state() private _loading = true;
  @state() private _saving = false;
  @state() private _error?: string;
  @state() private _policy?: AiConsentPolicyView;
  @state() private _existing?: AiConsentView;
  @state() private _selected = new Set<string>();
  @state() private _acknowledged = false;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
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
    this._loading = true;
    this._error = undefined;
    try {
      const connection = this.data?.connection;
      if (!connection) return;
      const [policy, consents] = await Promise.all([
        fetchAiConsentPolicy(() => this.#authConfig()),
        fetchAiConsents(() => this.#authConfig(), connection.id),
      ]);
      this._policy = policy;
      this._existing = consents.find((c) => c.active) ?? consents[0];
      this._selected = new Set(this._existing?.dataCategories ?? []);
    } catch (error) {
      this._error =
        requestErrorKind(error) === "forbidden"
          ? this.localize.term("contentStudio_aiConnectionsForbidden")
          : this.localize.term("contentStudio_statusFailed");
    } finally {
      this._loading = false;
    }
  }

  #toggleCategory(id: string, checked: boolean): void {
    const next = new Set(this._selected);
    if (checked) next.add(id);
    else next.delete(id);
    this._selected = next;
  }

  async #grant(): Promise<void> {
    if (!this.data?.connection || !this._policy || this._saving) return;
    if (!this._acknowledged || this._selected.size === 0) {
      this._error = this.localize.term("contentStudio_aiConsentIncomplete");
      return;
    }
    this._saving = true;
    this._error = undefined;
    try {
      await grantAiConsent(() => this.#authConfig(), {
        connectionId: this.data.connection.id,
        siteRootKey: this.data.connection.siteScopeKey,
        dataCategories: [...this._selected],
        policyVersion: this._policy.policyVersion,
        acknowledged: true,
      });
      this.value = { saved: true };
      this.modalContext?.submit();
    } catch (error) {
      this._error =
        requestErrorKind(error) === "forbidden"
          ? this.localize.term("contentStudio_aiConnectionsForbidden")
          : this.localize.term("contentStudio_statusFailed");
    } finally {
      this._saving = false;
    }
  }

  async #revoke(): Promise<void> {
    if (!this._existing?.active || this._saving) return;
    this._saving = true;
    this._error = undefined;
    try {
      await revokeAiConsent(() => this.#authConfig(), this._existing.id, this._existing.revision);
      this.value = { saved: true };
      this.modalContext?.submit();
    } catch (error) {
      this._error =
        requestErrorKind(error) === "forbidden"
          ? this.localize.term("contentStudio_aiConnectionsForbidden")
          : this.localize.term("contentStudio_statusFailed");
    } finally {
      this._saving = false;
    }
  }

  override render() {
    const connection = this.data?.connection;
    const policy = this._policy;
    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_aiConsentTitle")}>
        <div class="body">
          ${this._loading
            ? html`<p role="status">${this.localize.term("contentStudio_statusLoading")}</p>`
            : nothing}
          ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
          ${!this._loading && connection && policy
            ? html`
                <p class="meta">
                  ${this.localize.term(
                    "contentStudio_aiConsentDestination",
                    connection.endpointHost || connection.endpointBaseUrl,
                  )}
                </p>
                <h3>${policy.title}</h3>
                ${policy.paragraphs.map((p) => html`<p>${p}</p>`)}
                <p class="meta">${this.localize.term("contentStudio_aiConsentPolicyVersion", policy.policyVersion)}</p>

                <fieldset>
                  <legend>${this.localize.term("contentStudio_aiConsentCategories")}</legend>
                  ${policy.dataCategories.map(
                    (cat) => html`<label class="check">
                      <uui-checkbox
                        .checked=${this._selected.has(cat.id)}
                        @change=${(e: Event) =>
                          this.#toggleCategory(cat.id, (e.target as HTMLInputElement).checked)}>
                        ${cat.label}
                      </uui-checkbox>
                    </label>`,
                  )}
                </fieldset>

                <p class="meta">
                  ${this.localize.term("contentStudio_aiConsentNeverSent")}
                  ${policy.neverSent.join("; ")}
                </p>

                <label class="check">
                  <uui-checkbox
                    .checked=${this._acknowledged}
                    @change=${(e: Event) =>
                      (this._acknowledged = (e.target as HTMLInputElement).checked)}>
                    ${policy.acknowledgement}
                  </uui-checkbox>
                </label>

                ${this._existing?.active
                  ? html`<p class="ok" role="status">
                      ${this.localize.term("contentStudio_aiConsentActive")}
                    </p>`
                  : nothing}
              `
            : nothing}
        </div>
        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.modalContext?.reject()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          ${this._existing?.active
            ? html`<uui-button
                look="secondary"
                color="danger"
                .state=${this._saving ? "waiting" : undefined}
                @click=${() => void this.#revoke()}
                >${this.localize.term("contentStudio_aiConsentRevoke")}</uui-button
              >`
            : nothing}
          <uui-button
            look="primary"
            color="positive"
            .state=${this._saving ? "waiting" : undefined}
            @click=${() => void this.#grant()}
            >${this.localize.term("contentStudio_aiConsentGrant")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .body {
      display: grid;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-5);
    }
    fieldset {
      border: 1px solid var(--uui-color-divider);
      padding: var(--uui-size-space-3);
    }
    .check {
      display: block;
      margin: var(--uui-size-space-2) 0;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .ok {
      color: var(--uui-color-positive);
    }
  `;
}

export default ContentStudioAiConsentModalElement;
