import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_PROPERTY_CONTEXT } from "@umbraco-cms/backoffice/property";
import type {
  UmbPropertyEditorConfigCollection,
  UmbPropertyEditorUiElement,
} from "@umbraco-cms/backoffice/property-editor";
import { UmbFormControlMixin, UMB_VALIDATION_EMPTY_LOCALIZATION_KEY } from "@umbraco-cms/backoffice/validation";
import { UMB_MEDIA_ENTITY_TYPE, UmbMediaItemRepository } from "@umbraco-cms/backoffice/media";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import "@umbraco-cms/backoffice/media";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  describeError,
  fetchConfiguration,
  fetchDefaultDestination,
  fetchPreview,
  planImport,
  resolveImportDestination,
  type MediaPreviewDto,
} from "../api/media-order-api.js";
import { chooseUploadFolder } from "../import/choose-destination.js";
import { selectionFromDrop, selectionFromInput, type FolderSelection } from "../import/folder-selection.js";
import { ImportRunner, newOperationKey, PHASE_LABELS, type ImportProgress } from "../import/import-runner.js";
import { createImportTransport } from "../import/import-transport.js";
import { UMBFY_FOLDER_IMPORT_MODAL } from "../modals/tokens.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import {
  checkFiles,
  mergeSelection,
  parseConfig,
  remainingCapacity,
  resolvePattern,
  type MediaPickerEntry,
  type SmartPickerConfig,
  type UploadedMedia,
} from "./smart-picker.model.js";

type DocumentIdentity = { getUnique(): string | null | undefined; getIsNew(): boolean | undefined };

type Notice = { tone: "positive" | "warning" | "danger"; title: string; lines?: string[] };

/**
 * UMBFY Smart Media Picker: the native Media Picker (umb-input-rich-media, Umbraco.MediaPicker3 values) plus
 * Upload files, Upload folder and drag-and-drop, all through the Smart Folder Import pipeline.
 */
@customElement("umbfy-smart-media-picker-property-editor-ui")
export class UmbfySmartMediaPickerPropertyEditorUiElement
  extends UmbFormControlMixin<MediaPickerEntry[] | undefined, typeof UmbLitElement>(UmbLitElement)
  implements UmbPropertyEditorUiElement
{
  @property({ type: Boolean }) mandatory?: boolean;
  @property({ type: String }) mandatoryMessage = UMB_VALIDATION_EMPTY_LOCALIZATION_KEY;
  @property({ type: Boolean, reflect: true }) readonly = false;

  @state() private _config: SmartPickerConfig = parseConfig(() => undefined);
  @state() private _alias?: string;
  @state() private _variantId?: string;
  @state() private _dragging = false;
  @state() private _progress?: ImportProgress;
  @state() private _notice?: Notice;
  @state() private _destinationKey: string | null = null;
  @state() private _destinationName?: string;
  /** The configured upload folder is off limits for this user, so one of their own is used. */
  @state() private _destinationFallback = false;
  @state() private _canUseRoot = false;
  @state() private _details?: Map<string, MediaPreviewDto>;
  @state() private _showDetails = false;
  @state() private _concurrency = 3;
  /** Uploading uses the Media section's import API; editors without that section only get Choose. */
  @state() private _canUseMediaSection = false;

  #getAuth = createAuthConfigLoader(this);
  #runner?: ImportRunner;
  #document?: DocumentIdentity;
  #busy = false;
  #destinationReady?: Promise<void>;

  set config(config: UmbPropertyEditorConfigCollection | undefined) {
    if (!config) return;
    this._config = parseConfig((alias) => config.getValueByAlias(alias));
    this._destinationKey = this._config.destinationKey;
    this._destinationName = undefined;
    this._destinationFallback = false;
    this.#destinationReady = undefined;
  }

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_CONTEXT, (context) => {
      this.observe(context?.alias, (alias) => (this._alias = alias), "_alias");
      this.observe(context?.variantId, (variantId) => (this._variantId = variantId?.toString() || "invariant"), "_variant");
    });
    // Present for documents, including blocks edited inside a document; absent elsewhere (then no {ContentKey}).
    this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
      this.#document = context as unknown as DocumentIdentity | undefined;
    });
    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
      this.observe(
        context?.allowedSections,
        (sections) => (this._canUseMediaSection = !!sections?.includes("Umb.Section.Media")),
        "_sections",
      );
    });
    void fetchConfiguration(this.#getAuth)
      .then((c) => (this._concurrency = (c.limits as { importUploadConcurrency?: number }).importUploadConcurrency ?? 3))
      .catch(() => undefined);
  }

  override updated(changed: Map<PropertyKey, unknown>) {
    super.updated(changed as never);
    if (this.#canUpload) void this.#ensureDestination();
  }

  /** Resolves, once per configuration, a folder this user may upload to: the configured one or one of their own. */
  #ensureDestination(): Promise<void> {
    return (this.#destinationReady ??= this.#useAccessibleDestination());
  }

  async #useAccessibleDestination() {
    const configured = this._destinationKey;
    try {
      const destination = await fetchDefaultDestination(this.#getAuth, configured);
      this._canUseRoot = destination.canUseRoot;
      if (this._destinationKey !== configured) return; // Changed meanwhile.
      this._destinationKey = destination.key;
      this._destinationName = destination.name ?? undefined;
      this._destinationFallback = destination.isFallback;
    } catch {
      // Uploading reports why the folder can't be used.
      if (configured) await this.#loadDestinationName(configured);
    }
  }

  override firstUpdated() {
    const input = this.shadowRoot?.querySelector("umb-input-rich-media");
    if (input) this.addFormControlElement(input as never);
  }

  override disconnectedCallback() {
    super.disconnectedCallback();
    // Leaving the editor mid-upload stops new uploads; what was already created stays in Media.
    void this.#runner?.cancel();
  }

  override focus() {
    return (this.shadowRoot?.querySelector("umb-input-rich-media") as HTMLElement | null)?.focus();
  }

  get #entries(): MediaPickerEntry[] {
    return (this.value ?? []) as MediaPickerEntry[];
  }

  #setEntries(entries: MediaPickerEntry[]) {
    this.value = entries.length ? entries : undefined;
    this._details = undefined;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #onInputChange(event: Event) {
    const value = (event.target as HTMLElement & { value?: MediaPickerEntry[] }).value ?? [];
    this.#setEntries(value);
  }

  async #loadDestinationName(key: string) {
    try {
      const { data } = await new UmbMediaItemRepository(this).requestItems([key]);
      const item = data?.[0] as { name?: string; variants?: Array<{ name: string }> } | undefined;
      this._destinationName = item?.name ?? item?.variants?.[0]?.name ?? "Selected folder";
    } catch {
      this._destinationName = "Selected folder";
    }
  }

  async #chooseDestination() {
    const key = await chooseUploadFolder(this, "Upload to", this._canUseRoot);
    if (key === undefined) return;
    this._destinationKey = key;
    this._destinationName = undefined;
    this._destinationFallback = false;
    if (key) await this.#loadDestinationName(key);
  }

  #notify(notice: Notice) {
    this._notice = notice;
    void this.getContext(UMB_NOTIFICATION_CONTEXT)
      .then((ctx) => ctx?.peek(notice.tone === "danger" ? "danger" : notice.tone === "warning" ? "warning" : "positive", {
        data: { headline: notice.title, message: notice.lines?.slice(0, 3).join(" · ") ?? "" },
      }))
      .catch(() => undefined);
  }

  /** Base folder + optional pattern ("Products/{ContentKey}") → the folder uploads go to. */
  async #resolveDestination(): Promise<{ key: string | null; note?: string }> {
    await this.#ensureDestination();
    const base = this._destinationKey;
    const pattern = this._config.destinationPattern;
    if (!pattern) return { key: base };
    const resolved = resolvePattern(pattern, {
      contentKey: this.#document?.getUnique() ?? null,
      isNew: this.#document?.getIsNew() ?? !this.#document,
    });
    if (resolved.usedFallback) {
      return {
        key: base,
        note: "This page has not been saved yet, so files go to the upload folder instead of a folder for this page.",
      };
    }
    if (!resolved.segments.length) return { key: base };
    const folder = await resolveImportDestination(this.#getAuth, base, resolved.segments);
    return { key: folder.key };
  }

  #capacityProblem(count: number): string | undefined {
    if (!this._config.autoSelect) return undefined;
    if (!this._config.multiple && count > 1) return "This property holds one item. Upload one file, or upload several and pick one with Browse media.";
    const remaining = remainingCapacity(this.#entries, this._config);
    if (this._config.multiple && count > remaining) {
      return remaining === 0
        ? `This property already has the maximum of ${this._config.max} item(s). Remove some before uploading.`
        : `This property can take ${remaining} more item(s), but ${count} were selected. Choose fewer files.`;
    }
    return undefined;
  }

  // ----- Upload files (picker, or files dropped on the property) ------------------------------------------------

  async #uploadFiles(files: File[]) {
    if (this.#busy || !files.length) return;
    const checked = checkFiles(files, this._config);
    const rejected = checked.rejected.map((r) => `${r.name}: ${r.reason}`);
    if (this._config.maxFilesPerUpload > 0 && checked.accepted.length > this._config.maxFilesPerUpload) {
      this.#notify({ tone: "danger", title: `Upload at most ${this._config.maxFilesPerUpload} file(s) at a time.` });
      return;
    }
    if (!checked.accepted.length) {
      this.#notify({ tone: "danger", title: "None of the files can be uploaded here.", lines: rejected });
      return;
    }
    const capacity = this.#capacityProblem(checked.accepted.length);
    if (capacity) {
      this.#notify({ tone: "danger", title: capacity, lines: rejected });
      return;
    }

    this.#busy = true;
    this._notice = undefined;
    this._progress = { phase: "preparing", filesTotal: checked.accepted.length, filesDone: 0, filesFailed: 0, bytesTotal: 0, bytesDone: 0, filesSkipped: 0, foldersDone: 0, foldersTotal: 0 };
    try {
      const destination = await this.#resolveDestination();
      const selection = selectionFromInput(checked.accepted);
      const operationKey = newOperationKey();
      const request = {
        operationKey,
        destinationKey: destination.key,
        includeRoot: false,
        folderConflict: this._config.folderConflict,
        fileConflict: this._config.fileConflict,
        files: selection.files.map((f) => ({ clientItemId: f.clientItemId, relativePath: f.relativePath, sizeBytes: f.file.size })),
      };

      // Plan first: the server applies the site's upload rules and tells us the media type of each file.
      const plan = await planImport(this.#getAuth, request);
      const planned = new Map(plan.files.map((f) => [f.clientItemId, f]));
      const accepted = this._config.allowedMediaTypeKeys;
      const notAllowed = plan.files.filter(
        (f) => ["create", "rename", "keepBoth"].includes(f.action) && accepted?.length && f.mediaTypeKey && !accepted.includes(f.mediaTypeKey),
      );
      for (const f of plan.files.filter((x) => x.action === "reject" || x.action === "skip")) {
        rejected.push(`${f.path}: ${f.reason ?? "Not allowed"}`);
      }
      for (const f of notAllowed) rejected.push(`${f.path}: ${f.mediaTypeName ?? "This type"} is not accepted by this property`);
      const uploadIds = new Set(
        plan.files.filter((f) => ["create", "rename", "keepBoth"].includes(f.action) && !notAllowed.includes(f)).map((f) => f.clientItemId),
      );
      if (!uploadIds.size) {
        this.#notify({ tone: "danger", title: "None of the files can be uploaded here.", lines: rejected });
        return;
      }

      const files = selection.files.filter((f) => uploadIds.has(f.clientItemId));
      this.#runner = new ImportRunner(createImportTransport(this, this.#getAuth), this._concurrency, (p) => (this._progress = p));
      const result = await this.#runner.run({ ...request, files: request.files.filter((f) => uploadIds.has(f.clientItemId)) }, files);

      const createdById = new Map(result.created.map((c) => [c.clientItemId, c.mediaKey]));
      const uploaded: UploadedMedia[] = files
        .filter((f) => createdById.has(f.clientItemId))
        .map((f) => {
          const p = planned.get(f.clientItemId);
          return { mediaKey: createdById.get(f.clientItemId)!, mediaTypeAlias: p?.mediaTypeAlias ?? "", mediaTypeKey: p?.mediaTypeKey, name: p?.finalName ?? f.file.name };
        });
      const failed = result.failures.map((f) => `${f.path}: ${f.reason}`);
      this.#finishUpload(uploaded, [...rejected, ...failed], destination.note, result.phase === "cancelled");
    } catch (error) {
      const message = (error as { userMessage?: string }).userMessage ?? describeError(error, "The upload could not be started.");
      this.#notify({ tone: "danger", title: message, lines: rejected });
    } finally {
      this.#busy = false;
      this._progress = undefined;
      this.#runner = undefined;
    }
  }

  #finishUpload(uploaded: UploadedMedia[], problems: string[], note: string | undefined, cancelled: boolean) {
    const lines = [...problems];
    if (note) lines.unshift(note);
    let selected = 0;
    if (this._config.autoSelect && uploaded.length) {
      const merged = mergeSelection(this.#entries, uploaded, this._config, newOperationKey);
      selected = merged.added.length;
      if (selected) this.#setEntries(merged.value);
      lines.push(...merged.notSelected.map((n) => `${n.name}: not selected (${n.reason})`));
    }
    const title = cancelled
      ? `Upload cancelled. ${uploaded.length} file(s) were added to Media${selected ? ` and selected` : ""}.`
      : `${uploaded.length} file(s) uploaded${selected ? `, ${selected} selected` : ""}.`;
    const tone: Notice["tone"] = !uploaded.length ? "danger" : lines.length ? "warning" : "positive";
    this.#notify({
      tone,
      title: selected ? `${title} Save the page to keep the selection.` : title,
      lines,
    });
  }

  // ----- Upload folder (shared Smart Folder Import wizard) -----------------------------------------------------

  async #uploadFolder(initialSelection?: FolderSelection) {
    if (this.#busy) return;
    this.#busy = true;
    try {
      const destination = await this.#resolveDestination();
      const value = await umbOpenModal(this, UMBFY_FOLDER_IMPORT_MODAL, {
        data: {
          destinationKey: destination.key,
          destinationFallback: this._destinationFallback,
          lockDestination: !this._config.allowChooseDestination,
          selectionMode: this._config.autoSelect,
          includeRoot: this._config.includeRootFolder,
          folderConflict: this._config.folderConflict,
          fileConflict: this._config.fileConflict,
          initialSelection,
        },
      }).catch(() => undefined);
      if (value?.created) {
        this.#finishUpload(value.created, [], destination.note, false);
      }
    } catch (error) {
      this.#notify({ tone: "danger", title: describeError(error, "The folder upload could not be started.") });
    } finally {
      this.#busy = false;
    }
  }

  #onFilesPicked(event: Event) {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    input.value = "";
    void this.#uploadFiles(files);
  }

  #onDragOver(event: DragEvent) {
    if (!this.#canUpload || !this._config.allowDragDrop || !event.dataTransfer?.types.includes("Files")) return;
    event.preventDefault();
    this._dragging = true;
  }

  async #onDrop(event: DragEvent) {
    if (!this.#canUpload || !this._config.allowDragDrop || !event.dataTransfer) return;
    event.preventDefault();
    this._dragging = false;
    const selection = await selectionFromDrop(event.dataTransfer);
    if (selection.hasHierarchy) {
      if (this._config.allowUploadFolder) await this.#uploadFolder(selection);
      else this.#notify({ tone: "danger", title: "Folders cannot be uploaded to this property; drop files instead." });
    } else if (this._config.allowUploadFiles) {
      await this.#uploadFiles(selection.files.map((f) => f.file));
    }
  }

  get #canUpload() {
    return !this.readonly && this._canUseMediaSection && (this._config.allowUploadFiles || this._config.allowUploadFolder);
  }

  async #toggleDetails() {
    this._showDetails = !this._showDetails;
    if (!this._showDetails || this._details) return;
    const map = new Map<string, MediaPreviewDto>();
    await Promise.all(
      this.#entries.slice(0, 50).map(async (e) => {
        try {
          map.set(e.mediaKey, await fetchPreview(this.#getAuth, e.mediaKey));
        } catch {
          // Not indexed yet or no access: the card still shows the item.
        }
      }),
    );
    this._details = map;
  }

  // ----- Render ------------------------------------------------------------------------------------------------

  override render() {
    const c = this._config;
    return html`
      <div
        class=${this._dragging ? "wrap dragging" : "wrap"}
        @dragover=${this.#onDragOver}
        @dragleave=${() => (this._dragging = false)}
        @drop=${this.#onDrop}
      >
        ${c.allowBrowse || this.#entries.length
          ? html`<umb-input-rich-media
              .alias=${this._alias}
              .allowedContentTypeIds=${c.allowedMediaTypeKeys}
              .focalPointEnabled=${c.focalPointEnabled}
              .value=${this.#entries}
              .max=${c.max}
              .min=${c.min}
              .preselectedCrops=${c.crops}
              .startNode=${c.startNodeKey ? { unique: c.startNodeKey, entityType: UMB_MEDIA_ENTITY_TYPE } : undefined}
              .variantId=${this._variantId}
              .required=${this.mandatory}
              .requiredMessage=${this.mandatoryMessage}
              ?multiple=${c.multiple}
              ?readonly=${this.readonly || !c.allowBrowse}
              @change=${this.#onInputChange}
            ></umb-input-rich-media>`
          : nothing}
        ${this.#canUpload ? this.#renderUploadBar() : nothing} ${this.#renderProgress()} ${this.#renderNotice()}
        ${c.showDetails && this.#entries.length ? this.#renderDetails() : nothing}
        ${this._dragging ? html`<div class="drop-hint" aria-hidden="true">Drop to upload</div>` : nothing}
      </div>
    `;
  }

  #renderUploadBar() {
    const c = this._config;
    const busy = !!this._progress;
    return html`
      <div class="bar" role="group" aria-label="Upload media">
        ${c.allowUploadFiles
          ? html`<label class=${busy ? "action disabled" : "action"}>
              <input type="file" ?multiple=${c.multiple} ?disabled=${busy} @change=${this.#onFilesPicked}
                accept=${c.allowedExtensions.length ? c.allowedExtensions.map((e) => `.${e}`).join(",") : nothing} />
              <uui-icon name="icon-cloud-upload"></uui-icon> Upload files
            </label>`
          : nothing}
        ${c.allowUploadFolder
          ? html`<uui-button compact look="secondary" label="Upload folder" ?disabled=${busy} @click=${() => this.#uploadFolder()}>
              <uui-icon name="icon-folder"></uui-icon> Upload folder
            </uui-button>`
          : nothing}
        <span class="destination">
          to <strong>${this._destinationKey ? (this._destinationName ?? "…") : "Media root"}</strong>${c.destinationPattern
            ? html` <span class="muted">/ ${c.destinationPattern}</span>`
            : nothing}
          ${c.allowChooseDestination
            ? html`<uui-button compact look="placeholder" label="Change upload folder" ?disabled=${busy} @click=${() => this.#chooseDestination()}>Change</uui-button>`
            : nothing}
        </span>
        ${c.allowDragDrop ? html`<span class="muted hint">or drop files here</span>` : nothing}
      </div>
    `;
  }

  #renderProgress() {
    const p = this._progress;
    if (!p) return nothing;
    const percent = p.bytesTotal > 0 ? Math.round((p.bytesDone / p.bytesTotal) * 100) : 0;
    return html`
      <div class="progress" role="status" aria-live="polite">
        <span>${PHASE_LABELS[p.phase]}… ${p.filesDone} of ${p.filesTotal} file(s)${p.filesFailed ? html`, <span class="danger">${p.filesFailed} failed</span>` : nothing}</span>
        <div class="track"><span style="width:${percent}%"></span></div>
        <uui-button compact look="placeholder" label="Cancel upload" @click=${() => this.#runner?.cancel()}>Cancel</uui-button>
      </div>
    `;
  }

  #renderNotice() {
    const n = this._notice;
    if (!n) return nothing;
    return html`
      <div class="notice ${n.tone}" role=${n.tone === "danger" ? "alert" : "status"}>
        <div class="notice-head">
          <strong>${n.title}</strong>
          <uui-button compact label="Dismiss" @click=${() => (this._notice = undefined)}><uui-icon name="icon-wrong"></uui-icon></uui-button>
        </div>
        ${n.lines?.length
          ? html`<ul>${n.lines.slice(0, 20).map((l) => html`<li>${l}</li>`)}${n.lines.length > 20 ? html`<li>…and ${n.lines.length - 20} more</li>` : nothing}</ul>`
          : nothing}
      </div>
    `;
  }

  #renderDetails() {
    return html`
      <div class="details">
        <button type="button" class="link" @click=${() => this.#toggleDetails()} aria-expanded=${this._showDetails ? "true" : "false"}>
          ${this._showDetails ? "Hide file details" : "Show file details"}
        </button>
        ${this._showDetails
          ? this._details
            ? html`<table>
                <thead><tr><th>Name</th><th>Type</th><th>Size</th><th>Dimensions</th></tr></thead>
                <tbody>
                  ${this.#entries.map((e) => {
                    const d = this._details!.get(e.mediaKey);
                    return html`<tr>
                      <td>${d?.name ?? "—"}</td>
                      <td>${d?.extension ? `.${d.extension}` : "—"}</td>
                      <td>${formatMediaBytes(d?.fileSizeBytes)}</td>
                      <td>${d?.width && d?.height ? `${d.width} × ${d.height}` : "—"}</td>
                    </tr>`;
                  })}
                </tbody>
              </table>`
            : html`<uui-loader-bar></uui-loader-bar>`
          : nothing}
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .wrap {
      position: relative;
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
      border-radius: var(--uui-border-radius);
    }
    .wrap.dragging {
      outline: 2px dashed var(--uui-color-interactive);
      outline-offset: 4px;
    }
    .drop-hint {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      background: color-mix(in srgb, var(--uui-color-surface) 85%, transparent);
      font-weight: 700;
      pointer-events: none;
    }
    .bar {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-2) var(--uui-size-space-3);
    }
    .action {
      position: relative;
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-1) var(--uui-size-space-3);
      min-height: 28px;
      border: 1px solid var(--uui-color-border-emphasis);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      font-weight: 600;
      font-size: var(--uui-type-small-size);
      cursor: pointer;
    }
    .action:hover {
      border-color: var(--uui-color-interactive);
    }
    .action:focus-within {
      outline: 2px solid var(--uui-color-focus);
    }
    .action.disabled {
      opacity: 0.5;
      pointer-events: none;
    }
    .action input {
      position: absolute;
      inset: 0;
      opacity: 0;
      width: 100%;
      cursor: pointer;
    }
    .destination {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      min-width: 0;
    }
    .muted,
    .hint {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .progress {
      display: grid;
      grid-template-columns: 1fr auto;
      gap: var(--uui-size-space-1) var(--uui-size-space-3);
      align-items: center;
      font-size: var(--uui-type-small-size);
    }
    .track {
      grid-column: 1 / -1;
      height: 6px;
      border-radius: 3px;
      background: var(--uui-color-border);
      overflow: hidden;
    }
    .track span {
      display: block;
      height: 100%;
      background: var(--uui-color-positive);
      transition: width 200ms ease;
    }
    .danger {
      color: var(--uui-color-danger);
    }
    .notice {
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      font-size: var(--uui-type-small-size);
    }
    .notice.positive {
      border-left-color: var(--uui-color-positive);
    }
    .notice.warning {
      border-left-color: var(--uui-color-warning);
    }
    .notice.danger {
      border-left-color: var(--uui-color-danger);
    }
    .notice-head {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-2);
      align-items: flex-start;
    }
    .notice ul {
      margin: var(--uui-size-space-1) 0 0;
      padding-left: var(--uui-size-space-5);
      max-height: 10rem;
      overflow: auto;
    }
    .details table {
      width: 100%;
      border-collapse: collapse;
      font-size: var(--uui-type-small-size);
    }
    .details th,
    .details td {
      text-align: left;
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
      border-bottom: 1px solid var(--uui-color-border);
    }
    .link {
      border: 0;
      background: none;
      padding: 0;
      color: var(--uui-color-interactive);
      cursor: pointer;
      font: inherit;
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfySmartMediaPickerPropertyEditorUiElement;
export { UmbfySmartMediaPickerPropertyEditorUiElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-smart-media-picker-property-editor-ui": UmbfySmartMediaPickerPropertyEditorUiElement;
  }
}
