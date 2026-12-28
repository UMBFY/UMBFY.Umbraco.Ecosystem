import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { reviewStatusLabel, scalarText, type ReviewField } from "../services/conflict-review.model.js";
import type { ConflictReviewModalData, ConflictReviewResult } from "../services/conflict-review-modal.token.js";

@customElement("umbfy-conflict-review-modal")
export class ConflictReviewModalElement extends UmbModalBaseElement<ConflictReviewModalData, { reloaded: boolean }> {
  @state() private _result?: ConflictReviewResult;
  @state() private _loading = false;
  @state() private _message = "";
  #generation = 0;
  #unsubscribe?: () => void;

  override firstUpdated(): void {
    this.#unsubscribe = this.data?.subscribe(() => {
      ++this.#generation;
      this._result = undefined;
      this._loading = false;
      this._message = "The workspace or saved revision changed. Refresh the comparison.";
    });
    void this.#load();
  }

  override disconnectedCallback(): void {
    ++this.#generation;
    this.#unsubscribe?.();
    this.#unsubscribe = undefined;
    this._result = undefined;
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    const data = this.data;
    if (!data) return;
    const generation = ++this.#generation;
    this._loading = true;
    this._result = undefined;
    this._message = "";
    try {
      const result = await data.load();
      if (generation !== this.#generation) return;
      if (!data.isCurrent()) {
        this._message = "The original workspace is no longer available.";
        return;
      }
      this._result = result;
    } catch {
      if (generation === this.#generation) this._message = "Comparison is unavailable. Your draft has not been changed.";
    } finally {
      if (generation === this.#generation) this._loading = false;
    }
  }

  async #reload(): Promise<void> {
    if (!this.data?.isCurrent() || !this._result || this._loading) return;
    // The native workspace adapter checks the actual dirty flag again and explicitly confirms a destructive reload.
    this._loading = true;
    try {
      if (await this.data.reload()) {
        this.value = { reloaded: true };
        this._submitModal();
      }
    } catch {
      this._message = "Could not reload the saved version. Check your workspace and try again.";
    } finally { this._loading = false; }
  }

  async #copy(field: ReviewField): Promise<void> {
    if (!this.data?.isCurrent() || !this._result || field.manualOnly || typeof field.mine !== "string") return;
    try {
      await navigator.clipboard.writeText(field.mine);
      this._message = "Your text was copied.";
    } catch { this._message = "Clipboard unavailable. Select the text to copy it manually."; }
  }

  #field(field: ReviewField) {
    return html`<section class="field" data-review-status=${field.status}>
      <div class="field-title">
        <div><strong>${field.alias}</strong><small>${field.culture ?? "Shared field"}${field.segment ? " · Segmented" : ""}</small></div>
        <uui-tag color=${field.status === "overlap" ? "danger" : field.status === "remote-only" || field.status === "manual" ? "warning" : "default"}>${reviewStatusLabel(field.status)}</uui-tag>
      </div>
      ${field.manualOnly ? html`<p>Review this field manually in its native editor. Values cannot be safely compared here.</p>` : html`
        <div class="comparison">
          <div><small>Original</small><p>${scalarText(field.original)}</p></div>
          <div><small>Your draft</small><p>${scalarText(field.mine)}</p></div>
          <div><small>Latest saved</small><p>${scalarText(field.latest)}</p></div>
        </div>
        ${typeof field.mine === "string" && (field.status === "local-only" || field.status === "overlap") ? html`
          <uui-button compact look="outline" label=${"Copy your " + field.alias + " text"} @click=${() => void this.#copy(field)}>
            <uui-icon name="icon-documents"></uui-icon> Copy your text
          </uui-button>` : nothing}
      `}
    </section>`;
  }

  override render() {
    const comparison = this._result?.comparison;
    const count = comparison?.fields.filter(field => field.status === "overlap").length ?? 0;
    return html`<umb-body-layout headline="Review saved changes">
      <div class="body">
        ${this._result?.resourceName ? html`<strong>${this._result.resourceName}</strong>` : nothing}
        <p>Compare the original values, your current draft and the latest saved values. Nothing is saved, merged or reloaded by opening this review.</p>
        ${this._loading ? html`<uui-loader></uui-loader>` : nothing}
        ${this._message ? html`<p role="status">${this._message}</p>` : nothing}
        ${this._result?.message ? html`<p role="status">${this._result.message}</p>` : nothing}
        ${comparison ? html`
          <div class="summary">
            <strong>${comparison.fields.length} changed fields</strong>
            <small>${comparison.culture ?? "Entire item"} · ${count} overlapping edits</small>
          </div>
          ${comparison.fields.length ? comparison.fields.map(field => this.#field(field)) :
            html`<p>No changed top-level properties were found in this scope. Other saved changes (such as publishing, the name, or another language) may still exist.</p>`}
          ${comparison.truncated ? html`<p>Showing the first 100 changed fields. Review the remaining fields in the native editor.</p>` : nothing}
        ` : nothing}
        <p class="note">Return to editing to reconcile values manually. Reloading may discard unsaved changes, including fields not listed here.</p>
      </div>
      <uui-button slot="actions" look="outline" label="Refresh comparison" ?disabled=${this._loading} @click=${() => void this.#load()}>Refresh</uui-button>
      <uui-button slot="actions" look="outline" label="Reload saved version" ?disabled=${this._loading || !this._result?.comparison} @click=${() => void this.#reload()}>Reload saved version</uui-button>
      <uui-button slot="actions" look="primary" label="Return to editing" @click=${() => this._rejectModal()}>Return to editing</uui-button>
    </umb-body-layout>`;
  }

  static override styles = css`
    .body { display: grid; gap: var(--uui-size-space-4); padding: var(--uui-size-space-4); min-width: 0; }
    p { margin: 0; overflow-wrap: anywhere; }
    .summary, .field { display: grid; gap: var(--uui-size-space-3); padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); }
    .field-title { display: flex; gap: var(--uui-size-space-3); justify-content: space-between; align-items: flex-start; }
    .field-title div { min-width: 0; overflow-wrap: anywhere; }
    small { display: block; color: var(--uui-color-text-alt); }
    .comparison { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--uui-size-space-3); }
    .comparison > div { min-width: 0; padding: var(--uui-size-space-3); background: var(--uui-color-surface-alt); border-radius: var(--uui-border-radius); }
    .comparison p { white-space: pre-wrap; overflow-wrap: anywhere; max-height: 160px; overflow: auto; margin-top: var(--uui-size-space-2); }
    .note { color: var(--uui-color-text-alt); }
    @media (max-width: 650px) { .comparison { grid-template-columns: 1fr; } }
  `;
}
export default ConflictReviewModalElement;
export { ConflictReviewModalElement as element };
