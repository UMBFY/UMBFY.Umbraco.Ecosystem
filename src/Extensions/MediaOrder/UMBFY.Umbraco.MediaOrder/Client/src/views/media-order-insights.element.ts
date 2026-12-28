import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  describeError,
  downloadCsv,
  fetchIndexStatus,
  fetchInsights,
  fetchMediaTypeLabels,
  requestIndexRebuild,
  type MediaIndexHealthDto,
  type MediaInsightFileItemDto,
  type MediaInsightsDto,
  type MediaInsightTypeStatDto,
} from "../api/media-order-api.js";
import { barWidth, formatRelative, summariseIndexHealth } from "../insights/index-health.model.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import { MediaTypeLabels } from "../utils/media-type-labels.js";
import { editMediaPath, navigateTo, openCollectionsWith } from "../utils/navigation.js";

const POLL_MS = 5000;

@customElement("umbfy-media-order-insights")
export class UmbfyMediaOrderInsightsElement extends UmbLitElement {
  @state() private _insights?: MediaInsightsDto;
  @state() private _index?: MediaIndexHealthDto;
  @state() private _labels = new MediaTypeLabels();
  @state() private _loading = true;
  @state() private _error?: string;
  @state() private _notice?: { tone: "positive" | "danger"; text: string };
  @state() private _rebuilding = false;
  @state() private _exporting = false;

  #getAuth = createAuthConfigLoader(this);
  #poll?: number;

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
    void fetchMediaTypeLabels(this.#getAuth)
      .then((labels) => (this._labels = new MediaTypeLabels(labels)))
      .catch(() => undefined);
  }

  override disconnectedCallback() {
    super.disconnectedCallback();
    window.clearTimeout(this.#poll);
  }

  async #load() {
    this._loading = !this._insights;
    this._error = undefined;
    try {
      const [insights, index] = await Promise.all([
        fetchInsights(this.#getAuth),
        fetchIndexStatus(this.#getAuth).catch(() => undefined),
      ]);
      this._insights = insights;
      this._index = index;
      this.#schedulePoll();
    } catch (error) {
      this._error = describeError(error, "Insights could not be loaded.");
    } finally {
      this._loading = false;
    }
  }

  #schedulePoll() {
    window.clearTimeout(this.#poll);
    const state = this._index?.rebuildState;
    if (state === "Running" || state === "Pending" || (this._index?.hashPending ?? 0) > 0) {
      this.#poll = window.setTimeout(() => void this.#load(), POLL_MS);
    }
  }

  async #rebuild() {
    this._rebuilding = true;
    this._notice = undefined;
    try {
      await requestIndexRebuild(this.#getAuth);
      this._notice = {
        tone: "positive",
        text: "Rebuild queued. It runs in the background on the scheduling server; you can leave this page.",
      };
      await this.#load();
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, "The rebuild could not be started.") };
    } finally {
      this._rebuilding = false;
    }
  }

  async #export() {
    this._exporting = true;
    try {
      await downloadCsv(this.#getAuth, "/insights/export", "media-index-report.csv");
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, "The report could not be downloaded.") };
    } finally {
      this._exporting = false;
    }
  }

  override render() {
    if (this._loading) {
      return html`<div class="state"><uui-loader></uui-loader></div>`;
    }
    if (this._error || !this._insights) {
      return html`
        <div class="state error" role="alert">
          <uui-icon name="icon-alert"></uui-icon>
          <p>${this._error ?? "Insights are unavailable."}</p>
          <uui-button look="primary" label="Try again" @click=${() => this.#load()}>Try again</uui-button>
        </div>
      `;
    }

    const insights = this._insights;
    return html`
      <div class="page">
        <header class="head">
          <div>
            <h2>Media insights</h2>
            <p class="muted">
              ${insights.isScoped
                ? "Figures cover the media folders you have access to."
                : "Figures cover the whole media library."}
              Sizes are what Umbraco recorded at upload, not measured disk usage.
            </p>
          </div>
          <div class="head-actions">
            <uui-button look="secondary" label="Download report" ?disabled=${this._exporting} @click=${() => this.#export()}>
              <uui-icon name="icon-download-alt"></uui-icon> Download report (CSV)
            </uui-button>
            <uui-button look="secondary" label="Refresh" @click=${() => this.#load()}>
              <uui-icon name="icon-refresh"></uui-icon>
            </uui-button>
          </div>
        </header>

        ${this._notice
          ? html`<div class="notice ${this._notice.tone}" role="status">${this._notice.text}</div>`
          : nothing}
        ${this.#renderHealth(insights)}

        <section class="cards" aria-label="Summary">
          ${this.#metric("Files", insights.totalItems.toLocaleString(), "icon-picture")}
          ${this.#metric("Total size", formatMediaBytes(insights.totalBytes), "icon-box")}
          ${this.#metric(
            "Large files",
            insights.largeFileCount.toLocaleString(),
            "icon-alert",
            `Over ${formatMediaBytes(insights.largeFileThresholdBytes)}`,
            insights.largeFileCount > 0 ? () => this.#openSmart("largeFiles", "Large files") : undefined,
          )}
          ${insights.duplicateDetectionEnabled
            ? this.#metric(
                "Duplicate groups",
                insights.duplicateGroupCount.toLocaleString(),
                "icon-documents",
                "Identical content",
                insights.duplicateGroupCount > 0 ? () => this.#openSmart("exactDuplicates", "Exact duplicates") : undefined,
              )
            : nothing}
          ${this.#metric(
            "Missing metadata",
            insights.missingMetadataCount.toLocaleString(),
            "icon-info",
            "Size, type or dimensions",
            insights.missingMetadataCount > 0 ? () => this.#openSmart("missingMetadata", "Missing metadata") : undefined,
          )}
          ${this.#metric(
            "Needs attention",
            (insights.failedCount ?? 0).toLocaleString(),
            "icon-wrong",
            "Could not be read",
            (insights.failedCount ?? 0) > 0 ? () => this.#openSmart("indexFailed", "Needs attention") : undefined,
          )}
        </section>

        <div class="columns">
          ${this.#renderTypes(insights.types ?? [])}
          <div class="stack">
            ${this.#renderFileList("Largest files", insights.largestFiles ?? [], "fileSizeBytes")}
            ${this.#renderFileList("Recent uploads", insights.recentUploads ?? [], "createDateUtc")}
          </div>
        </div>
      </div>
    `;
  }

  #openSmart(id: string, label: string) {
    openCollectionsWith({ smartCollection: id }, label);
  }

  #renderHealth(insights: MediaInsightsDto) {
    const summary = summariseIndexHealth(this._index);
    const index = this._index;
    const canRebuild = !insights.isScoped && index?.enabled !== false;
    return html`
      <section class="health ${summary.tone}" aria-label="Index health">
        <div class="health-main">
          <uui-icon
            name=${summary.tone === "positive" ? "icon-check" : summary.tone === "danger" ? "icon-alert" : "icon-time"}
          ></uui-icon>
          <div>
            <h3>${summary.title}</h3>
            <p>${summary.text}</p>
            ${summary.progress !== undefined
              ? html`<div class="progress" role="progressbar" aria-valuemin="0" aria-valuemax="100"
                  aria-valuenow=${summary.progress}><span style="width:${summary.progress}%"></span></div>`
              : nothing}
          </div>
        </div>
        ${index && !insights.isScoped
          ? html`<dl class="health-stats">
              <div><dt>Files</dt><dd>${index.files.toLocaleString()}</dd></div>
              <div><dt>Folders</dt><dd>${index.folders.toLocaleString()}</dd></div>
              <div><dt>Awaiting fingerprint</dt><dd>${index.hashPending.toLocaleString()}</dd></div>
              <div><dt>Unreadable</dt><dd>${index.failed.toLocaleString()}</dd></div>
              <div><dt>Last indexed</dt><dd>${formatRelative(index.lastIndexedUtc)}</dd></div>
              <div><dt>Last full rebuild</dt><dd>${formatRelative(index.completedUtc)}</dd></div>
            </dl>`
          : index
            ? html`<p class="muted">Last indexed ${formatRelative(index.lastIndexedUtc)}.</p>`
            : nothing}
        ${canRebuild
          ? html`<div class="health-actions">
              <uui-button
                look="secondary"
                label="Rebuild index"
                ?disabled=${this._rebuilding || index?.rebuildState === "Running" || index?.rebuildState === "Pending"}
                @click=${() => this.#rebuild()}
              >
                <uui-icon name="icon-sync"></uui-icon> Rebuild index
              </uui-button>
              <small class="muted">Re-reads every media item in the background. Safe to run at any time.</small>
            </div>`
          : nothing}
      </section>
    `;
  }

  #metric(label: string, value: string, icon: string, hint?: string, onOpen?: () => void) {
    const body = html`
      <uui-icon name=${icon}></uui-icon>
      <span class="label">${label}</span>
      <strong>${value}</strong>
      ${hint ? html`<small>${hint}</small>` : nothing}
      ${onOpen ? html`<span class="open">View <uui-icon name="icon-arrow-right"></uui-icon></span>` : nothing}
    `;
    return onOpen
      ? html`<button type="button" class="card action" @click=${onOpen} aria-label=${`${label}: ${value}. View items`}>
          ${body}
        </button>`
      : html`<div class="card">${body}</div>`;
  }

  #renderTypes(types: MediaInsightTypeStatDto[]) {
    const maxBytes = Math.max(0, ...types.map((t) => t.totalBytes));
    return html`
      <section class="panel" aria-label="Media by type">
        <h3>Media by type</h3>
        ${types.length === 0
          ? html`<p class="muted">No indexed files yet. Upload media or wait for the index to finish.</p>`
          : html`<ul class="types">
              ${types.map(
                (type) => html`
                  <li>
                    <button
                      type="button"
                      @click=${() =>
                        openCollectionsWith(
                          { mediaTypeAliases: [type.mediaTypeAlias] },
                          this._labels.label(type.mediaTypeAlias),
                        )}
                    >
                      <span class="type-name">
                        <uui-icon name=${this._labels.icon(type.mediaTypeAlias)}></uui-icon>
                        ${this._labels.label(type.mediaTypeAlias)}
                      </span>
                      <span class="type-figures">${type.count.toLocaleString()} · ${formatMediaBytes(type.totalBytes)}</span>
                      <span class="bar" aria-hidden="true"><span style="width:${barWidth(type.totalBytes, maxBytes)}%"></span></span>
                    </button>
                  </li>
                `,
              )}
            </ul>`}
      </section>
    `;
  }

  #renderFileList(title: string, items: MediaInsightFileItemDto[], figure: "fileSizeBytes" | "createDateUtc") {
    return html`
      <section class="panel" aria-label=${title}>
        <h3>${title}</h3>
        ${items.length === 0
          ? html`<p class="muted">Nothing to show yet.</p>`
          : html`<ol class="files">
              ${items.map(
                (item) => html`
                  <li>
                    <a
                      href=${editMediaPath(item.mediaKey)}
                      @click=${(event: Event) => {
                        event.preventDefault();
                        navigateTo(editMediaPath(item.mediaKey));
                      }}
                    >
                      <umb-imaging-thumbnail .unique=${item.mediaKey} .width=${64} .height=${64} mode="Crop"
                        .icon=${this._labels.icon(item.mediaTypeAlias)} .alt=${item.name} loading="lazy"></umb-imaging-thumbnail>
                      <span class="file-name">${item.name}</span>
                    </a>
                    <span class="muted">
                      ${figure === "fileSizeBytes"
                        ? formatMediaBytes(item.fileSizeBytes)
                        : formatRelative(item.createDateUtc)}
                    </span>
                  </li>
                `,
              )}
            </ol>`}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-layout-1);
      max-width: 90rem;
    }
    .head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
    }
    .head h2 {
      margin: 0 0 var(--uui-size-space-1);
    }
    .head-actions {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: flex-start;
    }
    .muted {
      color: var(--uui-color-text-alt);
      margin: 0;
    }
    .notice {
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
    }
    .notice.positive {
      border-color: var(--uui-color-positive);
    }
    .notice.danger {
      border-color: var(--uui-color-danger);
    }
    .health {
      display: grid;
      grid-template-columns: minmax(0, 1.4fr) minmax(0, 2fr);
      gap: var(--uui-size-space-4) var(--uui-size-layout-1);
      padding: var(--uui-size-space-5);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      background: var(--uui-color-surface);
    }
    @media (max-width: 900px) {
      .health {
        grid-template-columns: 1fr;
      }
    }
    .health.positive {
      border-left-color: var(--uui-color-positive);
    }
    .health.warning {
      border-left-color: var(--uui-color-warning);
    }
    .health.danger {
      border-left-color: var(--uui-color-danger);
    }
    .health-main {
      display: flex;
      gap: var(--uui-size-space-4);
    }
    .health-main > uui-icon {
      font-size: 1.6rem;
      flex: none;
    }
    .health h3 {
      margin: 0 0 var(--uui-size-space-1);
    }
    .health p {
      margin: 0;
    }
    .progress {
      margin-top: var(--uui-size-space-3);
      height: 6px;
      border-radius: 3px;
      background: var(--uui-color-border);
      overflow: hidden;
    }
    .progress span {
      display: block;
      height: 100%;
      background: var(--uui-color-warning);
      transition: width 300ms ease;
    }
    .health-stats {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: var(--uui-size-space-3);
      margin: 0;
    }
    .health-stats dt {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    .health-stats dd {
      margin: 0;
      font-weight: 700;
      font-variant-numeric: tabular-nums;
    }
    .health-actions {
      grid-column: 1 / -1;
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
      align-items: center;
    }
    .cards {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
      gap: var(--uui-size-space-4);
    }
    .card {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      color: inherit;
      font: inherit;
      text-align: left;
    }
    .card.action {
      cursor: pointer;
    }
    .card.action:hover {
      border-color: var(--uui-color-interactive-emphasis);
    }
    .card.action:focus-visible {
      outline: 2px solid var(--uui-color-focus);
    }
    .card .label {
      color: var(--uui-color-text-alt);
    }
    .card strong {
      font-size: 1.6rem;
      font-variant-numeric: tabular-nums;
    }
    .card small {
      color: var(--uui-color-text-alt);
    }
    .card .open {
      margin-top: auto;
      color: var(--uui-color-interactive);
      font-weight: 600;
      display: inline-flex;
      gap: 4px;
      align-items: center;
    }
    .columns {
      display: grid;
      grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr);
      gap: var(--uui-size-layout-1);
    }
    @media (max-width: 1100px) {
      .columns {
        grid-template-columns: 1fr;
      }
    }
    .stack {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-layout-1);
    }
    .panel {
      padding: var(--uui-size-space-5);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
    }
    .panel h3 {
      margin: 0 0 var(--uui-size-space-4);
    }
    ul,
    ol {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .types li + li {
      margin-top: var(--uui-size-space-2);
    }
    .types button {
      display: grid;
      grid-template-columns: 1fr auto;
      gap: 4px var(--uui-size-space-3);
      width: 100%;
      padding: var(--uui-size-space-2);
      border: 0;
      border-radius: var(--uui-border-radius);
      background: transparent;
      color: inherit;
      font: inherit;
      text-align: left;
      cursor: pointer;
    }
    .types button:hover {
      background: var(--uui-color-surface-emphasis);
    }
    .type-name {
      display: inline-flex;
      gap: var(--uui-size-space-2);
      align-items: center;
      font-weight: 600;
    }
    .type-figures {
      color: var(--uui-color-text-alt);
      font-variant-numeric: tabular-nums;
    }
    .bar {
      grid-column: 1 / -1;
      height: 6px;
      border-radius: 3px;
      background: var(--uui-color-border);
      overflow: hidden;
    }
    .bar span {
      display: block;
      height: 100%;
      background: var(--uui-color-interactive);
    }
    .files li {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-2) 0;
      border-bottom: 1px solid var(--uui-color-border);
    }
    .files li:last-child {
      border-bottom: 0;
    }
    .files a {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      min-width: 0;
      color: inherit;
      text-decoration: none;
    }
    .files umb-imaging-thumbnail {
      width: 36px;
      height: 36px;
      flex: none;
      display: block;
    }
    .file-name {
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      font-weight: 600;
    }
    .state {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-layout-2);
    }
    .state.error {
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
