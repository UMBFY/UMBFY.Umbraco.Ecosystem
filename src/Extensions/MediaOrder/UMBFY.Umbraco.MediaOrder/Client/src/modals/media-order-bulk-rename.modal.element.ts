import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  executeBulkRename,
  previewBulkRename,
  type MediaBulkOperationResultDto,
  type MediaRenamePattern,
  type MediaRenamePreviewItemDto,
} from "../api/media-order-api.js";
import type { BulkRenameModalData, BulkRenameModalValue } from "./tokens.js";

const PATTERNS: Array<{ value: MediaRenamePattern; label: string; example: string }> = [
  { value: 2, label: "Original name + number", example: "beach-photo-001" },
  { value: 0, label: "Product", example: "product-001" },
  { value: 1, label: "Campaign (dated)", example: "campaign-2026-11-001" },
];

@customElement("umbfy-media-order-bulk-rename-modal")
export class UmbfyMediaOrderBulkRenameModalElement extends UmbModalBaseElement<
  BulkRenameModalData,
  BulkRenameModalValue
> {
  @state() private _pattern: MediaRenamePattern = 2;
  @state() private _startNumber = 1;
  @state() private _padding = 3;
  @state() private _preview: MediaRenamePreviewItemDto[] = [];
  @state() private _result?: MediaBulkOperationResultDto;
  @state() private _busy = false;
  @state() private _error?: string;

  #getAuth = createAuthConfigLoader(this);

  get mediaKeys(): string[] {
    return this.data?.mediaKeys ?? [];
  }

  #close() {
    if (this._result) {
      this.value = { result: this._result };
      this._submitModal();
    } else {
      this._rejectModal();
    }
  }

  #buildRequest() {
    return {
      mediaKeys: this.mediaKeys,
      pattern: this._pattern,
      startNumber: this._startNumber,
      numberPadding: this._padding,
    };
  }

  async #preview() {
    if (!this.mediaKeys.length) {
      this._error = "No media selected.";
      return;
    }

    this._busy = true;
    this._error = undefined;
    this._result = undefined;
    try {
      this._preview = await previewBulkRename(this.#getAuth, this.#buildRequest());
    } catch (error) {
      this._preview = [];
      this._error = error instanceof Error ? error.message : "Preview failed";
    } finally {
      this._busy = false;
    }
  }

  async #confirm() {
    if (!this.mediaKeys.length) {
      this._error = "No media selected.";
      return;
    }

    this._busy = true;
    this._error = undefined;
    try {
      this._result = await executeBulkRename(this.#getAuth, this.#buildRequest());
      this._preview = [];
    } catch (error) {
      this._result = undefined;
      this._error = error instanceof Error ? error.message : "Rename failed";
    } finally {
      this._busy = false;
    }
  }

  #onPatternChange(event: Event) {
    const value = Number((event.target as HTMLSelectElement).value);
    this._pattern = (value === 0 || value === 1 || value === 2 ? value : 2) as MediaRenamePattern;
  }

  override render() {
    return html`
      <umb-body-layout headline="Rename ${this.mediaKeys.length} item(s)">
      <div class="pad">
        <p class="muted">Preview the new names first. Only the media name changes; files and URLs stay the same.</p>

        <div class="form">
          <label>
            Pattern
            <select .value=${String(this._pattern)} @change=${this.#onPatternChange}>
              ${PATTERNS.map(
                (pattern) =>
                  html`<option value=${String(pattern.value)} ?selected=${pattern.value === this._pattern}>
                    ${pattern.label} (e.g. ${pattern.example})
                  </option>`,
              )}
            </select>
          </label>
          <label>
            Start number
            <input
              type="number"
              min="0"
              .value=${String(this._startNumber)}
              @input=${(e: Event) => {
                this._startNumber = Number((e.target as HTMLInputElement).value) || 0;
              }}
            />
          </label>
          <label>
            Padding
            <input
              type="number"
              min="1"
              max="8"
              .value=${String(this._padding)}
              @input=${(e: Event) => {
                this._padding = Number((e.target as HTMLInputElement).value) || 1;
              }}
            />
          </label>
        </div>

        <div class="actions">
          <uui-button
            look="secondary"
            label="Preview"
            ?disabled=${this._busy}
            @click=${() => this.#preview()}
          >
            Preview
          </uui-button>
          <uui-button
            look="primary"
            color="positive"
            label="Confirm rename"
            ?disabled=${this._busy || !this._preview.length}
            @click=${() => this.#confirm()}
          >
            Confirm
          </uui-button>
        </div>

        ${this._busy ? html`<div class="status"><uui-loader></uui-loader></div>` : null}
        ${this._error ? html`<div class="error">${this._error}</div>` : null}
        ${this._result
          ? html`
              <div class="summary">
                Renamed ${this._result.successCount} of ${this._result.totalCount}
                (${this._result.failureCount} failed).
                ${this._result.summary ? html`<span>${this._result.summary}</span>` : null}
              </div>
            `
          : null}

        ${this._preview.length
          ? html`
              <table>
                <thead>
                  <tr>
                    <th>Original</th>
                    <th>Proposed</th>
                  </tr>
                </thead>
                <tbody>
                  ${this._preview.map(
                    (row) => html`
                      <tr>
                        <td>${row.originalName}</td>
                        <td>${row.proposedName}</td>
                      </tr>
                    `,
                  )}
                </tbody>
              </table>
            `
          : null}
      </div>
      <uui-button slot="actions" look="secondary" label="Close" @click=${() => this.#close()}>
        ${this._result ? "Done" : "Cancel"}
      </uui-button>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .pad {
      padding: var(--uui-size-layout-1);
      max-width: 48rem;
    }

    header {
      margin-bottom: var(--uui-size-space-4);
    }

    h2 {
      margin: 0;
      font-size: var(--uui-type-h4-size);
    }

    .muted {
      margin: var(--uui-size-space-1) 0 0;
      opacity: 0.7;
    }

    .form {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: var(--uui-size-space-3);
    }

    label {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
    }

    input,
    select {
      padding: var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
    }

    .actions {
      display: flex;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-4);
    }

    .status {
      margin-top: var(--uui-size-space-3);
    }

    .error {
      margin-top: var(--uui-size-space-3);
      color: var(--uui-color-danger);
    }

    .summary {
      margin-top: var(--uui-size-space-3);
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }

    table {
      width: 100%;
      margin-top: var(--uui-size-space-4);
      border-collapse: collapse;
    }

    th,
    td {
      text-align: left;
      padding: var(--uui-size-space-2);
      border-bottom: 1px solid var(--uui-color-border);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyMediaOrderBulkRenameModalElement;
export { UmbfyMediaOrderBulkRenameModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-bulk-rename-modal": UmbfyMediaOrderBulkRenameModalElement;
  }
}
