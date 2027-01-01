import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement, umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoSubmissionsApi, inboxError, type SubmissionDetail, type SubmissionField } from "../api/inqivo-submissions.js";
import type { SubmissionDetailsModalData, SubmissionDetailsModalValue } from "./inqivo-submission-details.modal.token.js";

const dates = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short", timeZone: "UTC" });

@customElement("umbfy-inqivo-submission-details-modal")
export class InqivoSubmissionDetailsModalElement extends UmbModalBaseElement<SubmissionDetailsModalData, SubmissionDetailsModalValue> {
  @state() private _detail?: SubmissionDetail;
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _copyFeedback = "";
  @state() private _canDelete = false;
  @state() private _deleting = false;
  @state() private _deleteError = "";
  #eraseRequest?: AbortController;
  #mayHaveErased = false;
  #read?: AbortController;
  #owner?: AbortSignal;
  #closing = false;
  readonly #ownerAbort = () => {
    this.#clear();
    if (!this.#closing && this.isConnected) {
      this.#closing = true;
      this._rejectModal();
    }
  };

  override connectedCallback(): void {
    super.connectedCallback();
    this.#closing = false;
    this.#mayHaveErased = false;
    this.#owner = this.data?.ownerSignal;
    if (this.#owner?.aborted) { this.#ownerAbort(); return; }
    this.#owner?.addEventListener("abort", this.#ownerAbort, { once: true });
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#closing = true;
    this.#owner?.removeEventListener("abort", this.#ownerAbort);
    this.#owner = undefined;
    this.#clear();
    super.disconnectedCallback();
  }

  #clear() {
    this.#read?.abort();
    this.#read = undefined;
    this.#eraseRequest?.abort(); this.#eraseRequest = undefined;
    this._canDelete = false; this._deleting = false; this._deleteError = "";
    this._detail = undefined;
    this._copyFeedback = "";
    this._error = "";
    this._loading = false;
  }
  #current(request: AbortController): boolean {
    return this.isConnected && !this.#closing && !this.#owner?.aborted && this.#read === request && !request.signal.aborted;
  }
  #close(denied?: SubmissionDetailsModalValue["denied"], erased = false) {
    if (this.#closing) return;
    this.#closing = true;
    this.#clear();
    this.value = denied ? { denied } : { erased, refresh: this.#mayHaveErased };
    this._submitModal();
  }
  async #load() {
    if (this.#closing || this.#owner?.aborted || this._deleting) return;
    const data = this.data;
    this.#clear();
    if (!data?.root || !data.submissionId) {
      this._error = inboxError(new FormsError("notFound"));
      return;
    }
    const request = new AbortController();
    this.#read = request;
    this._loading = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      request.signal.throwIfAborted();
      if (!auth) throw new FormsError("unauthorized");
      // Pass resource selectors only. Every open/refresh obtains fresh authorized data from the server.
      const api = new InqivoSubmissionsApi(auth.getOpenApiConfiguration());
      const detail = await api.detail(data.root, data.submissionId, request.signal);
      if (!this.#current(request)) return;
      this._detail = detail;
      try {
        const access = await api.deleteAccess(data.root, request.signal);
        if (this.#current(request)) this._canDelete = access.allowed === true;
      } catch (error) {
        if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden")) throw error;
        // Optional action must fail closed without losing an otherwise authorized detail.
      }
    } catch (error) {
      if (!this.#current(request)) return;
      if (error instanceof FormsError && (error.kind === "forbidden" || error.kind === "unauthorized")) {
        this.#close(error.kind);
      } else {
        this._error = inboxError(error);
        if (error instanceof FormsError && error.kind === "notFound") this.#mayHaveErased = true;
      }
    } finally {
      if (this.#current(request)) this._loading = false;
    }
  }
  #eraseCurrent(request: AbortController) {
    return this.isConnected && !this.#closing && !this.#owner?.aborted && this.#eraseRequest === request && !request.signal.aborted;
  }

  async #erase() {
    const detail = this._detail, data = this.data;
    if (!this._canDelete || !detail || !data || this._loading || this._deleting || this.#closing || this.#owner?.aborted) return;
    const request = new AbortController();
    this.#eraseRequest = request;
    this._deleting = true; this._deleteError = "";
    try {
      try {
        await umbOpenModal(this, UMB_CONFIRM_MODAL, {
          data: {
            headline: "Permanently delete submission?",
            content: html`<p>This permanently removes the submitted values and consent evidence from Inqivo.</p>
              <p>Any contact and lead generated by this submission's workflow, including its notes and activity, are also erased. Independently entered CRM records are preserved.</p>
              <p>Deletion cannot be undone. The form and its published versions are not affected. A metadata-only deletion event is recorded.</p>`,
            confirmLabel: "Permanently delete", cancelLabel: "Cancel", color: "danger",
          },
        });
      } catch { return; }
      if (!this.#eraseCurrent(request) || this._detail !== detail) return;
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      request.signal.throwIfAborted();
      if (!auth) throw new FormsError("unauthorized");
      this.#mayHaveErased = true;
      data.onErasureAttempt();
      await new InqivoSubmissionsApi(auth.getOpenApiConfiguration()).erase(data.root, detail.summary.formId, data.submissionId, request.signal);
      if (this.#eraseCurrent(request)) this.#close(undefined, true);
    } catch (error) {
      if (!this.#eraseCurrent(request)) return;
      if (error instanceof FormsError) {
        if (error.kind === "unauthorized") { this.#close("unauthorized"); return; }
        if (error.kind === "notFound") { this.#close(); return; }
        if (error.kind === "forbidden") {
          this._canDelete = false;
          this._deleteError = "You no longer have permission to delete submissions.";
          // Recheck read authorization; a revoked read grant must purge the detail.
          this._deleting = false;
          await this.#load();
          if (this.isConnected && !this.#closing && this._detail)
            this._deleteError = "You no longer have permission to delete submissions.";
          return;
        }
      }
      this._deleteError = "Unable to confirm deletion. Refresh the details before trying again.";
      this._canDelete = false;
    } finally {
      if (this.#eraseCurrent(request)) { this.#eraseRequest = undefined; this._deleting = false; }
    }
  }
  async #copyReference() {
    const detail = this._detail;
    if (!detail || this._loading || this._deleting || this.#closing || this.#owner?.aborted) return;
    try {
      // Only the opaque reference, not any visitor value, is copied to the clipboard.
      await navigator.clipboard.writeText(detail.summary.id);
      if (this.isConnected && this._detail === detail && !this.#closing) this._copyFeedback = "Reference copied.";
    } catch {
      if (this.isConnected && this._detail === detail && !this.#closing) this._copyFeedback = "Unable to copy. Select the reference and copy it manually.";
    }
  }
  #renderValue(field: SubmissionField) {
    if (!field.values.length) return html`<span class="muted">Not provided</span>`;
    if (field.kind === "checkbox") return html`<span>${field.values[0] === "true" ? "Yes" : "No"}</span>`;
    return field.values.length === 1 ? html`<span class="value-text">${field.values[0]}</span>`
      : html`<ul class="options">${field.values.map(value => html`<li>${value}</li>`)}</ul>`;
  }
  #renderDetail(detail: SubmissionDetail) {
    const fields = detail.fields.filter(field => field.kind !== "consent");
    return html`
      <uui-box>
        <header class="summary-header">
          <div class="summary-icon" aria-hidden="true"><uui-icon name="icon-inbox"></uui-icon></div>
          <div class="summary-name"><h2>${detail.summary.formName}</h2><p class="muted">Original published submission · read-only</p></div>
          <span class="accepted"><uui-icon name="icon-check"></uui-icon> Accepted</span>
        </header>
        <dl class="metadata">
          <div><dt>Published version</dt><dd>Version ${detail.summary.versionNumber}</dd></div>
          <div><dt>Received (UTC)</dt><dd><time datetime=${detail.summary.acceptedUtc}>${dates.format(new Date(detail.summary.acceptedUtc))}</time></dd></div>
          <div class="reference"><dt>Submission reference</dt><dd><code data-testid="inqivo-submission-reference">${detail.summary.id}</code></dd></div>
        </dl>
        <p class="copy-feedback" role="status" aria-live="polite">${this._copyFeedback}</p>
      </uui-box>
      <uui-box headline="Submitted values">
        ${fields.length ? html`<dl class="values">${fields.map(field => html`<div class="field">
          <dt>${field.label}</dt><dd>${this.#renderValue(field)}</dd></div>`)}</dl>` : html`<p class="muted">No other fields in this publication.</p>`}
      </uui-box>
      <uui-box headline="Consent evidence" data-testid="inqivo-consent-evidence">
        ${detail.consents.length ? html`<div class="consents">${detail.consents.map(consent => html`<article class="consent">
          <div class="consent-heading"><strong>${consent.label}</strong>
            <span class="consent-state ${consent.granted ? "granted" : ""}">${consent.granted ? "Granted" : "Not granted"}</span></div>
          ${consent.helpText ? html`<p>${consent.helpText}</p>` : nothing}
        </article>`)}</div>` : html`<p class="muted">No consent fields in this publication.</p>`}
      </uui-box>
    `;
  }
  override render() {
    return html`<umb-body-layout headline="Submission details">
      <section class="body" data-testid="inqivo-submission-detail" aria-label="Submission details" aria-busy=${this._loading || this._deleting}>
        ${this._loading ? html`<uui-box><p role="status"><uui-loader></uui-loader> Loading submission…</p></uui-box>` : nothing}
        ${this._error ? html`<uui-box><p class="error" role="alert">${this._error}</p></uui-box>` : nothing}
        ${this._deleteError ? html`<uui-box><p class="error" role="alert">${this._deleteError}</p></uui-box>` : nothing}
        ${this._detail ? this.#renderDetail(this._detail) : nothing}
      </section>
      ${this._detail ? html`<uui-button slot="actions" label="Copy reference" look="secondary" ?disabled=${this._loading || this._deleting} @click=${() => void this.#copyReference()}>
        <uui-icon name=${this._copyFeedback === "Reference copied." ? "icon-check" : "icon-copy"}></uui-icon>
        ${this._copyFeedback === "Reference copied." ? "Copied" : this._copyFeedback ? "Copy unavailable" : "Copy reference"}
      </uui-button>` : nothing}
      ${this._detail && this._canDelete ? html`<uui-button slot="actions" label="Delete submission" look="secondary" color="danger"
        ?disabled=${this._loading || this._deleting} @click=${() => void this.#erase()}>Delete</uui-button>` : nothing}
      <uui-button slot="actions" label="Refresh details" look="secondary" ?disabled=${this._loading || this._deleting} @click=${() => void this.#load()}>Refresh</uui-button>
      <uui-button slot="actions" label="Close submission" look="primary" ?disabled=${this._deleting} @click=${() => this.#close()}>Close</uui-button>
    </umb-body-layout>`;
  }

  static override styles = [UmbTextStyles, css`
    :host { display:block; width:100%; height:100%; min-width:0; min-height:0; color:var(--uui-color-text); }
    .body { display:grid; gap:var(--uui-size-space-5); min-width:0; }
    uui-box { min-width:0; }
    .summary-header { display:flex; align-items:center; flex-wrap:wrap; gap:var(--uui-size-space-4); padding-bottom:var(--uui-size-space-5); border-bottom:1px solid var(--uui-color-border); }
    .summary-icon { flex:0 0 auto; width:44px; height:44px; border-radius:var(--uui-border-radius); background:var(--uui-color-surface-alt); display:grid; place-items:center; font-size:24px; }
    .summary-name { flex:1 1 170px; min-width:0; }
    h2 { margin:0; font-size:1.25rem; overflow-wrap:anywhere; } p { margin:0; }
    .summary-name p { margin-top:4px; }
    .muted, dt { color:var(--uui-color-text-alt); }
    .accepted, .consent-state { display:inline-flex; align-items:center; gap:4px; padding:4px 10px; border-radius:var(--uui-border-radius); border:1px solid var(--uui-color-border); font-weight:600; white-space:nowrap; }
    .accepted, .granted { border-color:var(--uui-color-positive); color:var(--uui-color-positive); }
    .metadata { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); gap:var(--uui-size-space-4); margin:var(--uui-size-space-5) 0 0; }
    .reference { grid-column:1 / -1; }
    dt { font-size:.85rem; margin-bottom:var(--uui-size-space-1); font-weight:600; } dd { margin:0; overflow-wrap:anywhere; }
    .reference code { font-size:.85em; user-select:all; overflow-wrap:anywhere; }
    .copy-feedback:not(:empty) { margin-top:var(--uui-size-space-3); color:var(--uui-color-text-alt); }
    .values { margin:0; display:grid; gap:var(--uui-size-space-4); } .field { min-width:0; display:grid; gap:4px; }
    .values dt { color:var(--uui-color-text); font-size:inherit; }
    .values dd { padding:var(--uui-size-space-4); background:var(--uui-color-surface-alt); border-radius:var(--uui-border-radius); }
    .value-text, .consent p, .options { white-space:pre-wrap; overflow-wrap:anywhere; }
    .options { margin:0; padding-inline-start:var(--uui-size-space-5); }
    .consents { display:grid; gap:var(--uui-size-space-3); }
    .consent { border:1px solid var(--uui-color-border); padding:var(--uui-size-space-4); border-radius:var(--uui-border-radius); }
    .consent-heading { display:flex; flex-wrap:wrap; align-items:flex-start; justify-content:space-between; gap:var(--uui-size-space-3); }
    .consent-heading strong { flex:1 1 160px; overflow-wrap:anywhere; }
    .consent p { margin-top:var(--uui-size-space-2); color:var(--uui-color-text-alt); }
    .error { border-left:4px solid var(--uui-color-danger); padding:var(--uui-size-space-4); }
    @media (max-width:480px) { .metadata { grid-template-columns:minmax(0,1fr); } }
  `];
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-inqivo-submission-details-modal": InqivoSubmissionDetailsModalElement; }
}
export default InqivoSubmissionDetailsModalElement;
export { InqivoSubmissionDetailsModalElement as element };
