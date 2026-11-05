import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import { fetchDuplicates, fetchInsights, type MediaInsightsDto } from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";

@customElement("umbfy-media-order-insights")
export class UmbfyMediaOrderInsightsElement extends UmbLitElement {
  @state() private _insights?: MediaInsightsDto;
  @state() private _duplicateGroups = 0;
  @state() private _loading = true;
  @state() private _error?: string;

  #getAuth = createAuthConfigLoader(this);

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
  }

  async #load() {
    this._loading = true;
    this._error = undefined;
    try {
      const [insights, duplicates] = await Promise.all([
        fetchInsights(this.#getAuth),
        fetchDuplicates(this.#getAuth, 0, 1).catch(() => null),
      ]);
      this._insights = insights;
      this._duplicateGroups = duplicates?.totalGroups ?? insights.duplicateGroupCount ?? 0;
    } catch (error) {
      this._error = error instanceof Error ? error.message : "Failed to load insights";
    } finally {
      this._loading = false;
    }
  }

  override render() {
    if (this._loading) {
      return html`<div class="state"><uui-loader></uui-loader></div>`;
    }

    if (this._error) {
      return html`
        <div class="state error">
          <p>${this._error}</p>
          <uui-button look="primary" label="Retry" @click=${() => this.#load()}>Retry</uui-button>
        </div>
      `;
    }

    if (!this._insights) {
      return html`<div class="state empty">Insights are unavailable.</div>`;
    }

    const entries = Object.entries(this._insights.countByMediaType ?? {});

    return html`
      <div class="page">
        <header>
          <h2>Media Insights</h2>
          <p>
            Totals use the Media Order metadata index (logical media size). They are not a guarantee of
            physical storage consumption or reclaimable disk space.
          </p>
        </header>
        <div class="cards">
          ${this.#metric("Total items", String(this._insights.totalItems))}
          ${this.#metric("Indexed size", formatMediaBytes(this._insights.totalBytes))}
          ${this.#metric("Large files", String(this._insights.largeFileCount))}
          ${this.#metric("Missing metadata", String(this._insights.missingMetadataCount))}
          ${this.#metric("Duplicate groups", String(this._duplicateGroups))}
        </div>
        <section>
          <h3>Distribution by media type</h3>
          ${entries.length === 0
            ? html`<div class="empty">No indexed media yet.</div>`
            : html`
                <ul>
                  ${entries.map(
                    ([alias, count]) => html`<li><span>${alias || "(unknown)"}</span><strong>${count}</strong></li>`,
                  )}
                </ul>
              `}
        </section>
      </div>
    `;
  }

  #metric(label: string, value: string) {
    return html`
      <div class="card">
        <span>${label}</span>
        <strong>${value}</strong>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }

    header p {
      max-width: 48rem;
      opacity: 0.8;
    }

    .cards {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
      gap: var(--uui-size-space-3);
      margin: var(--uui-size-layout-1) 0;
    }

    .card {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
      background: var(--uui-color-surface);
    }

    .card strong {
      font-size: 1.4rem;
    }

    ul {
      list-style: none;
      padding: 0;
      margin: 0;
      max-width: 28rem;
    }

    li {
      display: flex;
      justify-content: space-between;
      padding: var(--uui-size-space-2) 0;
      border-bottom: 1px solid var(--uui-color-border);
    }

    .state,
    .empty {
      padding: var(--uui-size-layout-1);
    }

    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyMediaOrderInsightsElement;
export { UmbfyMediaOrderInsightsElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-insights": UmbfyMediaOrderInsightsElement;
  }
}
