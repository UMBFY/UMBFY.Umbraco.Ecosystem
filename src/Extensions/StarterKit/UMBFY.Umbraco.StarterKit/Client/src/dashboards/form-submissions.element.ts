import { css, html, customElement, state, nothing, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { deleteSubmission, downloadSubmissionsCsv, fetchSubmissions, type FormSubmission } from "../api/starter-sites.api.js";
import { UmbfyStarterKitPageElement } from "./starter-kit-page.js";

const DELIVERY_LABELS: Record<string, { label: string; color: "positive" | "warning" | "danger" | "default" }> = {
  sent: { label: "Emailed", color: "positive" },
  "email-not-configured": { label: "Saved — email not configured", color: "warning" },
  "no-recipient": { label: "Saved — no recipient set", color: "warning" },
  "email-failed": { label: "Saved — email failed", color: "danger" },
  pending: { label: "Saved", color: "default" },
};

/**
 * The enquiries sent through contact forms. An editor sees those of the websites they may open; the export and
 * deleting are for administrators, as in the API.
 */
@customElement("umbfy-sk-form-submissions")
export class UmbfyFormSubmissionsElement extends UmbfyStarterKitPageElement {
  protected readonly headline = "Form submissions";
  protected readonly description = "Messages sent through the contact forms of your websites, also when email is not set up.";

  @state() private _submissions: FormSubmission[] = [];
  @state() private _submissionTotal = 0;
  @state() private _submissionsLoaded = false;
  @state() private _expanded = new Set<string>();
  @state() private _listError = false;

  protected override willUpdate(changed: PropertyValues): void {
    super.willUpdate(changed);
    if (changed.has("_getConfig") && this._getConfig) void this.#loadSubmissions();
  }

  async #loadSubmissions(more = false): Promise<void> {
    if (!this._getConfig) return;
    const skip = more ? this._submissions.length : 0;
    try {
      const list = await fetchSubmissions(this._getConfig, skip, 50);
      this._submissions = more ? [...this._submissions, ...list.items] : list.items;
      this._submissionTotal = list.total;
      this._listError = false;
    } catch {
      this._listError = true;
    }
    this._submissionsLoaded = true;
  }

  async #delete(item: FormSubmission): Promise<void> {
    if (!this._getConfig || !confirm(`Delete the message from ${item.name}? This cannot be undone.`)) return;
    await deleteSubmission(this._getConfig, item.key);
    this._submissions = this._submissions.filter((s) => s.key !== item.key);
    this._submissionTotal = Math.max(0, this._submissionTotal - 1);
  }

  protected renderPage() {
    if (this._listError) {
      return html`<uui-box>
        <p class="error">The messages could not be loaded.</p>
        <uui-button look="secondary" label="Try again" @click=${() => this.#loadSubmissions()}>Try again</uui-button>
      </uui-box>`;
    }
    if (!this._submissionsLoaded) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    return html`
      <uui-box headline="Messages (${this._submissionTotal})">
        <div slot="header-actions">
          <uui-button look="secondary" label="Refresh" @click=${() => this.#loadSubmissions()}>Refresh</uui-button>
          ${this._isAdmin
            ? html`<uui-button look="secondary" label="Export CSV" ?disabled=${!this._submissionTotal} @click=${() => this._getConfig && downloadSubmissionsCsv(this._getConfig)}>Export CSV</uui-button>`
            : nothing}
        </div>
        ${this._submissions.length === 0
          ? html`<p class="muted">No messages yet. Messages sent through any Contact Form block appear here — even when email sending is not configured.</p>`
          : html`
              <uui-table aria-label="Form submissions">
                <uui-table-head>
                  <uui-table-head-cell>Received</uui-table-head-cell>
                  <uui-table-head-cell>From</uui-table-head-cell>
                  <uui-table-head-cell>Message</uui-table-head-cell>
                  <uui-table-head-cell>Status</uui-table-head-cell>
                  <uui-table-head-cell></uui-table-head-cell>
                </uui-table-head>
                ${this._submissions.map((s) => this.#renderRow(s))}
              </uui-table>
              ${this._submissions.length < this._submissionTotal
                ? html`<uui-button look="secondary" label="Load more" @click=${() => this.#loadSubmissions(true)}>Load more</uui-button>`
                : nothing}
            `}
      </uui-box>
    `;
  }

  #renderRow(s: FormSubmission) {
    const expanded = this._expanded.has(s.key);
    const delivery = DELIVERY_LABELS[s.deliveryStatus] ?? DELIVERY_LABELS.pending;
    const toggle = () => {
      const next = new Set(this._expanded);
      if (expanded) next.delete(s.key);
      else next.add(s.key);
      this._expanded = next;
    };
    return html`
      <uui-table-row>
        <uui-table-cell>${new Date(s.createdUtc).toLocaleString()}<br /><span class="muted">${s.formName}</span></uui-table-cell>
        <uui-table-cell>
          <strong>${s.name}</strong><br />
          <a href="mailto:${s.email}">${s.email}</a>
          ${s.phone ? html`<br /><span class="muted">${s.phone}</span>` : nothing}
          ${s.company ? html`<br /><span class="muted">${s.company}</span>` : nothing}
        </uui-table-cell>
        <uui-table-cell class="message">
          ${s.subject ? html`<strong>${s.subject}</strong><br />` : nothing}
          <span class=${expanded ? "full" : "clamp"}>${s.message}</span>
          ${s.message.length > 140 ? html`<button type="button" class="link" @click=${toggle}>${expanded ? "Show less" : "Show more"}</button>` : nothing}
        </uui-table-cell>
        <uui-table-cell><uui-tag color=${delivery.color} look="secondary">${delivery.label}</uui-tag></uui-table-cell>
        <uui-table-cell>
          ${this._isAdmin
            ? html`<uui-button compact look="secondary" color="danger" label="Delete message from ${s.name}" @click=${() => this.#delete(s)}>
              <uui-icon name="icon-trash"></uui-icon>
            </uui-button>`
            : nothing}
        </uui-table-cell>
      </uui-table-row>
    `;
  }

  static override styles = [
    ...UmbfyStarterKitPageElement.styles,
    css`
      .message { max-width: 32rem; white-space: pre-line; }
      .clamp { display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
      .link { background: none; border: 0; padding: 0; color: var(--uui-color-interactive); cursor: pointer; font: inherit; text-decoration: underline; }
      [slot="header-actions"] { display: flex; gap: var(--uui-size-space-3); }
    `,
  ];
}

export default UmbfyFormSubmissionsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-form-submissions": UmbfyFormSubmissionsElement;
  }
}
