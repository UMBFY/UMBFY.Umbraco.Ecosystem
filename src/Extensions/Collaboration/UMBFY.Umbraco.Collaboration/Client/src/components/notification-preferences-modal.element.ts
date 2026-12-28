import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion } from "../services/discussions-api.js";
import { NOTIFICATION_PREFERENCES_PATH, type NotificationPreferences } from "../services/notification-preferences-modal.token.js";

@customElement("umbfy-notification-preferences-modal")
export class NotificationPreferencesModalElement extends UmbModalBaseElement<Record<string, never>, NotificationPreferences> {
  @state() private _preferences?: NotificationPreferences;
  @state() private _loading = false;
  @state() private _saving = false;
  @state() private _error = "";
  #request?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    this._preferences = undefined;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const preferences = await requestDiscussion<NotificationPreferences>(await auth.getOpenApiConfiguration(),
        NOTIFICATION_PREFERENCES_PATH, "GET", undefined, request.signal);
      if (!request.signal.aborted) this._preferences = preferences;
    } catch {
      if (!request.signal.aborted) this._error = "Could not load notification preferences.";
    } finally { if (!request.signal.aborted) this._loading = false; }
  }

  #toggle(key: keyof NotificationPreferences, value: boolean): void {
    if (this._preferences && !this._saving) this._preferences = { ...this._preferences, [key]: value };
  }

  async #save(): Promise<void> {
    if (!this._preferences || this._saving || this._loading) return;
    const preferences = this._preferences;
    this._saving = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const saved = await requestDiscussion<NotificationPreferences>(await auth.getOpenApiConfiguration(),
        NOTIFICATION_PREFERENCES_PATH, "PUT", preferences);
      if (!this.isConnected) return;
      this.value = saved;
      this._submitModal();
    } catch {
      if (this.isConnected) this._error = "Could not save notification preferences. Try again.";
    } finally { this._saving = false; }
  }

  #option(key: keyof NotificationPreferences, label: string, description: string) {
    return html`<div class="option">
      <uui-checkbox label=${label} .checked=${this._preferences?.[key] ?? false} ?disabled=${this._saving}
        @change=${(event: Event) => this.#toggle(key, (event.target as HTMLElement & { checked: boolean }).checked)}>${label}</uui-checkbox>
      <p>${description}</p>
    </div>`;
  }

  override render() {
    return html`<umb-body-layout headline="Notification preferences">
      <div class="body">
        <p>Choose which new notifications appear in your personal inbox.</p>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._preferences ? html`
          ${this.#option("mentions", "Mentions", "When an editor mentions you in a discussion.")}
          ${this.#option("replies", "Discussion replies", "When an editor replies to a discussion you participate in.")}
          ${this.#option("taskReminders", "Task deadline reminders", "When an assigned task is due soon or overdue.")}
          <div class="required">
            <strong>Always on</strong>
            <p>Task assignments and status updates remain enabled. Your tasks and discussion history stay accessible.</p>
          </div>
          <small>Changes apply to future events, not existing notifications.</small>
        ` : nothing}
        <div role="status" aria-live="polite">${this._error}</div>
        ${!this._loading && !this._preferences ? html`<uui-button label="Retry preferences" @click=${() => void this.#load()}>Retry</uui-button>` : nothing}
      </div>
      <uui-button slot="actions" label="Cancel preferences" ?disabled=${this._saving} @click=${() => this._rejectModal()}>Cancel</uui-button>
      <uui-button slot="actions" look="primary" label="Save preferences" ?disabled=${this._saving || !this._preferences}
        @click=${() => void this.#save()}>Save</uui-button>
    </umb-body-layout>`;
  }

  static override styles = css`
    .body { display: grid; gap: var(--uui-size-space-5); padding: var(--uui-size-space-4); }
    .option { border-bottom: 1px solid var(--uui-color-border); padding-bottom: var(--uui-size-space-4); }
    .option p { margin: 4px 0 0; color: var(--uui-color-text-alt); }
    p { margin: 0; }
    .required { background: var(--uui-color-surface-alt); padding: var(--uui-size-space-4); border-radius: 4px; }
    .required p { margin-top: 4px; }
    small { color: var(--uui-color-text-alt); }
  `;
}
export default NotificationPreferencesModalElement;
export { NotificationPreferencesModalElement as element };
