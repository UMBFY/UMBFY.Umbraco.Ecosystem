import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbMediaItemRepository } from "@umbraco-cms/backoffice/media";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbRequestReloadChildrenOfEntityEvent } from "@umbraco-cms/backoffice/entity-action";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  describeError,
  downloadImportReport,
  fetchConfiguration,
  fetchDefaultDestination,
  planImport,
  type FileConflictPolicy,
  type FolderConflictPolicy,
  type MediaImportPlanDto,
  type MediaImportPlanRequestDto,
  type MediaImportStatusDto,
} from "../api/media-order-api.js";
import { chooseUploadFolder } from "../import/choose-destination.js";
import { selectionFromDrop, selectionFromInput, supportsFolderPicker, type FolderSelection } from "../import/folder-selection.js";
import { canHash, countFolders, hashFiles } from "../import/file-hash.js";
import { createImportTransport } from "../import/import-transport.js";
import { ACTION_LABELS, buildImportTree, type ImportTreeNode } from "../import/import-tree.js";
import {
  ImportRunner,
  newOperationKey,
  PHASE_LABELS,
  type ImportFailure,
  type ImportPhase,
  type ImportProgress,
} from "../import/import-runner.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import type { FolderImportModalData, FolderImportModalValue } from "./tokens.js";

type Step = "select" | "preview" | "running" | "done";

const FOLDER_CONFLICTS: Array<{ value: FolderConflictPolicy; label: string; hint: string }> = [
  { value: "merge", label: "Merge into the existing folder", hint: "Add the new files to the folder that already exists." },
  { value: "rename", label: "Create a new folder with a unique name", hint: "For example “Photos (1)”." },
  { value: "skip", label: "Skip the folder", hint: "Nothing inside it is imported." },
];

const FILE_CONFLICTS: Array<{ value: FileConflictPolicy; label: string; hint: string }> = [
  { value: "rename", label: "Rename the incoming file", hint: "For example “logo (1)”. Recommended." },
  { value: "keepBoth", label: "Keep both with the same name", hint: "Both items appear side by side." },
  { value: "skip", label: "Skip the file", hint: "The existing item stays as it is." },
];

const MAX_TREE_NODES = 400;

function formatDuration(ms: number): string {
  const seconds = Math.max(0, Math.round(ms / 1000));
  if (seconds < 60) return `${seconds} s`;
  return `${Math.floor(seconds / 60)} min ${seconds % 60} s`;
}

const MAX_ISSUES = 100;

@customElement("umbfy-media-order-folder-import-modal")
export class UmbfyMediaOrderFolderImportModalElement extends UmbModalBaseElement<FolderImportModalData, FolderImportModalValue> {
  @state() private _step: Step = "select";
  @state() private _selection?: FolderSelection;
  @state() private _destinationKey: string | null = null;
  @state() private _destinationName?: string;
  @state() private _destinationFallback = false;
  @state() private _canUseRoot = false;
  @state() private _includeRoot = true;
  @state() private _folderConflict: FolderConflictPolicy = "merge";
  @state() private _fileConflict: FileConflictPolicy = "rename";
  @state() private _plan?: MediaImportPlanDto;
  @state() private _planning = false;
  @state() private _error?: string;
  @state() private _dragging = false;
  @state() private _reading = false;
  @state() private _progress?: ImportProgress;
  @state() private _failures: ImportFailure[] = [];
  @state() private _status?: MediaImportStatusDto;
  @state() private _phase?: ImportPhase;
  @state() private _limits = { maxFiles: 1000, maxDepth: 10, concurrency: 3, enabled: true };
  @state() private _hashing?: { done: number; total: number };
  @state() private _result?: { bytesUploaded: number; durationMs: number };

  #hashes = new Map<string, string>();
  #hashAbort?: AbortController;

  #getAuth = createAuthConfigLoader(this);
  #runner?: ImportRunner;
  #operationKey = newOperationKey();
  #createdItems: Array<{ clientItemId: string; mediaKey: string }> = [];
  #folderPicker = supportsFolderPicker();
  #destinationReady: Promise<void> = Promise.resolve();

  override connectedCallback() {
    super.connectedCallback();
    this._destinationKey = this.data?.destinationKey ?? null;
    if (this.data?.includeRoot !== undefined) this._includeRoot = this.data.includeRoot;
    if (this.data?.folderConflict) this._folderConflict = this.data.folderConflict;
    if (this.data?.fileConflict) this._fileConflict = this.data.fileConflict;
    if (this.data?.initialSelection) queueMicrotask(() => this.#setSelection(this.data!.initialSelection!));
    this._destinationName = this.data?.destinationName ?? undefined;
    this._destinationFallback = this.data?.destinationFallback ?? false;
    this.#destinationReady = this.#useAccessibleDestination();
    void fetchConfiguration(this.#getAuth)
      .then((config) => {
        const limits = config.limits as typeof config.limits & { maxImportFiles?: number; maxImportDepth?: number; importUploadConcurrency?: number };
        const features = config.features as typeof config.features & { folderImport?: boolean };
        this._limits = {
          maxFiles: limits.maxImportFiles ?? 1000,
          maxDepth: limits.maxImportDepth ?? 10,
          concurrency: limits.importUploadConcurrency ?? 3,
          enabled: features.folderImport !== false,
        };
      })
      .catch(() => undefined);
  }

  override disconnectedCallback() {
    super.disconnectedCallback();
    if (this._step === "running") void this.#runner?.cancel();
  }

  /** Starts from a folder the user may upload to: the requested one, or one of their own media start folders. */
  async #useAccessibleDestination() {
    const requested = this._destinationKey;
    try {
      const destination = await fetchDefaultDestination(this.#getAuth, requested);
      this._canUseRoot = destination.canUseRoot;
      if (this._destinationKey !== requested) return; // Changed meanwhile.
      this._destinationKey = destination.key;
      this._destinationName = destination.name ?? undefined;
      this._destinationFallback ||= destination.isFallback;
    } catch {
      // Planning reports why the destination can't be used.
      if (requested && !this._destinationName) await this.#loadDestinationName(requested);
    }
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

  // ----- Selection -------------------------------------------------------------------------------------------

  #onInput(event: Event) {
    const input = event.target as HTMLInputElement;
    if (input.files?.length) this.#setSelection(selectionFromInput(input.files));
    input.value = "";
  }

  async #onDrop(event: DragEvent) {
    event.preventDefault();
    this._dragging = false;
    if (!event.dataTransfer) return;
    this._reading = true;
    try {
      this.#setSelection(await selectionFromDrop(event.dataTransfer, this._limits.maxFiles * 4));
    } catch {
      this._error = "The dropped items could not be read. Try the Choose folder button instead.";
    } finally {
      this._reading = false;
    }
  }

  #setSelection(selection: FolderSelection) {
    this._error = undefined;
    this._plan = undefined;
    if (!selection.files.length) {
      this._error = "That folder is empty.";
      return;
    }
    this._selection = selection;
    void this.#hashThenPlan(selection);
  }

  /** Fingerprints the files (for "identical file already exists" hints), then plans. Hashing never blocks import. */
  async #hashThenPlan(selection: FolderSelection) {
    this.#hashAbort?.abort();
    this.#hashes = new Map();
    if (canHash()) {
      const abort = new AbortController();
      this.#hashAbort = abort;
      this._hashing = { done: 0, total: selection.files.length };
      this.#hashes = await hashFiles(selection.files, {
        signal: abort.signal,
        onProgress: (done, total) => (this._hashing = { done, total }),
      });
      if (abort.signal.aborted || this._selection !== selection) return;
      this._hashing = undefined;
    }
    await this.#plan();
  }

  async #chooseDestination() {
    const key = await chooseUploadFolder(this, "Import into", this._canUseRoot);
    if (key === undefined) return;
    this._destinationKey = key;
    this._destinationName = undefined;
    this._destinationFallback = false;
    if (key) await this.#loadDestinationName(key);
    if (this._selection) void this.#plan();
  }

  #useRoot() {
    this._destinationKey = null;
    this._destinationName = undefined;
    if (this._selection) void this.#plan();
  }

  #request(): MediaImportPlanRequestDto {
    return {
      operationKey: this.#operationKey,
      destinationKey: this._destinationKey,
      includeRoot: this._includeRoot,
      folderConflict: this._folderConflict,
      fileConflict: this._fileConflict,
      files: (this._selection?.files ?? []).map((f) => ({
        clientItemId: f.clientItemId,
        relativePath: f.relativePath,
        sizeBytes: f.file.size,
        contentHash: this.#hashes.get(f.clientItemId) ?? null,
      })),
    };
  }

  async #plan() {
    if (!this._selection) return;
    this._planning = true;
    this._error = undefined;
    try {
      await this.#destinationReady;
      this._plan = await planImport(this.#getAuth, this.#request());
      this._step = "preview";
    } catch (error) {
      this._plan = undefined;
      this._error = (error as { userMessage?: string }).userMessage ?? describeError(error, "The folder could not be checked.");
    } finally {
      this._planning = false;
    }
  }

  #changeOption(patch: { includeRoot?: boolean; folderConflict?: FolderConflictPolicy; fileConflict?: FileConflictPolicy }) {
    if (patch.includeRoot !== undefined) this._includeRoot = patch.includeRoot;
    if (patch.folderConflict) this._folderConflict = patch.folderConflict;
    if (patch.fileConflict) this._fileConflict = patch.fileConflict;
    void this.#plan();
  }

  // ----- Run -------------------------------------------------------------------------------------------------

  async #start() {
    if (!this._selection || !this._plan) return;
    this._step = "running";
    this._failures = [];
    this.#runner = new ImportRunner(
      createImportTransport(this, this.#getAuth),
      this._limits.concurrency,
      (progress) => (this._progress = progress),
    );
    const result = await this.#runner.run(this.#request(), this._selection.files);
    this.#createdItems = result.created;
    this._result = { bytesUploaded: result.bytesUploaded, durationMs: result.durationMs };
    this.#finish(result.phase, result.failures, result.status);
  }

  async #retry() {
    if (!this.#runner || !this._selection) return;
    this._step = "running";
    const result = await this.#runner.retry(this._selection.files);
    this.#createdItems = result.created;
    // The runner's byte count already covers the whole import; only the retry's time is added.
    this._result = {
      bytesUploaded: result.bytesUploaded,
      durationMs: (this._result?.durationMs ?? 0) + result.durationMs,
    };
    this.#finish(result.phase, result.failures, result.status);
  }

  #finish(phase: ImportPhase, failures: ImportFailure[], status?: MediaImportStatusDto) {
    this._phase = phase;
    this._failures = failures;
    this._status = status;
    this._step = phase === "failed" && !status ? "preview" : "done";
    if (phase === "failed") this._error = this._progress?.message ?? "The import could not be started.";
    void this.#refreshTree();
  }

  async #refreshTree() {
    try {
      const events = await this.getContext(UMB_ACTION_EVENT_CONTEXT);
      events?.dispatchEvent(
        new UmbRequestReloadChildrenOfEntityEvent({
          entityType: this._destinationKey ? "media" : "media-root",
          unique: this._destinationKey,
        }),
      );
    } catch {
      // The tree refreshes on next navigation.
    }
  }

  async #cancel() {
    await this.#runner?.cancel();
  }

  async #downloadReport() {
    try {
      await downloadImportReport(this.#getAuth, this.#operationKey);
    } catch (error) {
      this._error = describeError(error, "The report could not be downloaded.");
    }
  }

  /** Selection mode: created media in the order the files were selected (deterministic, not completion order). */
  #useImported() {
    const byId = new Map(this.#createdItems.map((c) => [c.clientItemId, c.mediaKey]));
    const planned = new Map((this._plan?.files ?? []).map((f) => [f.clientItemId, f]));
    const created = (this._selection?.files ?? [])
      .filter((f) => byId.has(f.clientItemId))
      .map((f) => {
        const plan = planned.get(f.clientItemId);
        return {
          mediaKey: byId.get(f.clientItemId)!,
          mediaTypeAlias: plan?.mediaTypeAlias ?? "",
          mediaTypeKey: plan?.mediaTypeKey ?? null,
          name: plan?.finalName ?? f.relativePath,
          path: f.relativePath,
        };
      });
    this.value = { operationKey: this.#operationKey, created };
    this._submitModal();
  }

  #viewImported() {
    this.value = { operationKey: this.#operationKey };
    this._submitModal();
  }

  #close() {
    if (this._step === "done") {
      this.value = {};
      this._submitModal();
    } else {
      this._rejectModal();
    }
  }

  // ----- Render ----------------------------------------------------------------------------------------------

  override render() {
    return html`
      <umb-body-layout headline="Import Media Folder">
        <div class="body">
          <p class="lead">Upload an entire folder and preserve its structure in the Umbraco Media Library.</p>
          ${!this._limits.enabled
            ? html`<div class="callout danger">Folder import is turned off for this site.</div>`
            : this._step === "running"
              ? this.#renderRunning()
              : this._step === "done"
                ? this.#renderDone()
                : this.#renderSetup()}
        </div>
        ${this.#renderActions()}
      </umb-body-layout>
    `;
  }

  #renderSetup() {
    return html`
      ${this.#renderDropzone()} ${this._error ? html`<div class="callout danger" role="alert">${this._error}</div>` : nothing}
      ${this._selection ? this.#renderOptions() : nothing}
      ${this._hashing
        ? html`<div class="state"><uui-loader></uui-loader> Looking for files that already exist…
            ${this._hashing.done.toLocaleString()} of ${this._hashing.total.toLocaleString()}</div>`
        : nothing}
      ${this._planning ? html`<div class="state"><uui-loader></uui-loader> Checking the folder…</div>` : nothing}
      ${this._plan && !this._planning && !this._hashing ? this.#renderPreview(this._plan) : nothing}
    `;
  }

  #renderDropzone() {
    const selection = this._selection;
    return html`
      <div
        class=${this._dragging ? "dropzone dragging" : "dropzone"}
        @dragover=${(e: DragEvent) => {
          e.preventDefault();
          this._dragging = true;
        }}
        @dragleave=${() => (this._dragging = false)}
        @drop=${this.#onDrop}
      >
        <uui-icon name="icon-folder"></uui-icon>
        ${this._reading
          ? html`<p><uui-loader></uui-loader> Reading the folder…</p>`
          : selection
            ? html`<p>
                <strong>${selection.rootNames.length === 1 ? selection.rootNames[0] : `${selection.files.length} files`}</strong>
                · ${selection.files.length.toLocaleString()} file(s) · ${countFolders(selection.files).toLocaleString()} folder(s)
                · ${formatMediaBytes(selection.totalBytes)}
              </p>`
            : html`<p><strong>Drag a folder here</strong> or choose one from your computer.</p>`}
        <div class="pick">
          ${this.#folderPicker
            ? html`<label class="button">
                <input type="file" webkitdirectory multiple @change=${this.#onInput} />
                ${selection ? "Choose another folder" : "Choose folder"}
              </label>`
            : html`<label class="button">
                <input type="file" multiple @change=${this.#onInput} />
                Choose files
              </label>
              <small>This browser can't pick folders; files are imported without sub-folders.</small>`}
        </div>
        <small class="muted">Up to ${this._limits.maxFiles.toLocaleString()} files and ${this._limits.maxDepth} folder levels per import.
          Browsers do not report empty folders, so folders without files are not created.</small>
      </div>
    `;
  }

  #renderOptions() {
    return html`
      <div class="options">
        <fieldset>
          <legend>Import into</legend>
          <div class="destination">
            <uui-icon name=${this._destinationKey ? "icon-folder" : "icon-home"}></uui-icon>
            <strong>${this._destinationKey ? (this._destinationName ?? "Selected folder") : "Media root"}</strong>
            ${this.data?.lockDestination
              ? html`<small class="muted">${this._destinationFallback ? "Your media folder" : "Set by this property"}</small>`
              : html`<uui-button compact look="secondary" label="Choose a folder" @click=${() => this.#chooseDestination()}>Change</uui-button>`}
            ${this._destinationKey && this._canUseRoot && !this.data?.lockDestination
              ? html`<uui-button compact look="placeholder" label="Use the Media root" @click=${() => this.#useRoot()}>Use root</uui-button>`
              : nothing}
          </div>
          ${this._selection?.hasHierarchy
            ? html`<uui-toggle
                label=${`Create the “${this._selection.rootNames[0] ?? "selected"}” folder itself`}
                ?checked=${this._includeRoot}
                @change=${(e: Event) => this.#changeOption({ includeRoot: (e.target as HTMLInputElement).checked })}
              ></uui-toggle>
              <small class="muted">Turn off to import only what is inside the selected folder.</small>`
            : nothing}
        </fieldset>
        <fieldset>
          <legend>If a folder already exists</legend>
          ${FOLDER_CONFLICTS.map(
            (option) => html`<label class="radio">
              <input type="radio" name="folderConflict" .checked=${this._folderConflict === option.value}
                @change=${() => this.#changeOption({ folderConflict: option.value })} />
              <span><strong>${option.label}</strong><small>${option.hint}</small></span>
            </label>`,
          )}
        </fieldset>
        <fieldset>
          <legend>If a file already exists</legend>
          ${FILE_CONFLICTS.map(
            (option) => html`<label class="radio">
              <input type="radio" name="fileConflict" .checked=${this._fileConflict === option.value}
                @change=${() => this.#changeOption({ fileConflict: option.value })} />
              <span><strong>${option.label}</strong><small>${option.hint}</small></span>
            </label>`,
          )}
          <small class="muted">Existing media is never overwritten. To replace a file, use Replace file on the media item.</small>
        </fieldset>
      </div>
    `;
  }

  #renderPreview(plan: MediaImportPlanDto) {
    const s = plan.summary;
    const issues = plan.files.filter((f) => f.action === "reject" || (f.action === "skip" && f.errorCode !== "SystemFile"));
    let budget = MAX_TREE_NODES;
    return html`
      <section class="preview" aria-label="Preview">
        <h3>Preview</h3>
        <div class="summary">
          ${this.#stat("Folders to create", s.foldersToCreate)} ${this.#stat("Folders merged", s.foldersReused)}
          ${this.#stat("Files to upload", s.filesToUpload)} ${this.#stat("Renamed", s.filesRenamed, "warning")}
          ${this.#stat("Skipped", s.filesSkipped)} ${this.#stat("Not allowed", s.filesRejected, "danger")}
          ${s.filesAlreadyInLibrary ? this.#stat("Identical in library", s.filesAlreadyInLibrary, "warning") : nothing}
          <div class="stat"><span>Upload size</span><strong>${formatMediaBytes(s.bytesToUpload)}</strong></div>
        </div>
        ${plan.warnings.map((w) => html`<div class="callout warning">${w}</div>`)}
        ${issues.length
          ? html`<details class="issues" open>
              <summary>${issues.length} file(s) will not be imported</summary>
              <ul>
                ${issues.slice(0, MAX_ISSUES).map(
                  (f) => html`<li><code>${f.path}</code><span>${f.reason ?? "Not allowed"}</span></li>`,
                )}
                ${issues.length > MAX_ISSUES ? html`<li class="muted">…and ${issues.length - MAX_ISSUES} more (see the report after import)</li>` : nothing}
              </ul>
            </details>`
          : nothing}
        <div class="tree-tools">
          <uui-button compact look="placeholder" label="Expand all" @click=${() => this.#toggleTree(true)}>Expand all</uui-button>
          <uui-button compact look="placeholder" label="Collapse all" @click=${() => this.#toggleTree(false)}>Collapse all</uui-button>
        </div>
        <div class="tree" role="tree" aria-label="Folder structure">
          <div class="tree-root">
            <uui-icon name=${this._destinationKey ? "icon-folder" : "icon-home"}></uui-icon>
            ${plan.destinationName ?? this._destinationName ?? "Media root"}
          </div>
          ${buildImportTree(plan).map((node) => this.#renderNode(node, () => budget-- > 0))}
          ${budget < 0 ? html`<p class="muted">Large folder: only the first ${MAX_TREE_NODES} items are shown.</p>` : nothing}
        </div>
      </section>
    `;
  }

  #toggleTree(open: boolean) {
    this.shadowRoot?.querySelectorAll<HTMLDetailsElement>(".tree details").forEach((d) => (d.open = open));
  }

  #stat(label: string, value: number, tone?: "warning" | "danger") {
    return html`<div class=${value && tone ? `stat ${tone}` : "stat"}><span>${label}</span><strong>${value.toLocaleString()}</strong></div>`;
  }

  #renderNode(node: ImportTreeNode, take: () => boolean): unknown {
    if (!take()) return nothing;
    const badge = ACTION_LABELS[node.action] ?? { label: node.action, color: "default" as const };
    const label = html`
      <uui-icon name=${node.kind === "folder" ? "icon-folder" : "icon-document"}></uui-icon>
      <span class="name">${node.finalName !== node.name && node.kind === "folder" ? `${node.name} → ${node.finalName}` : node.kind === "file" ? node.name : node.finalName}</span>
      ${node.kind === "file" && node.action !== "reject" && node.action !== "skip" && node.finalName !== node.name.replace(/\.[^.]+$/, "")
        ? html`<span class="muted">→ ${node.finalName}</span>`
        : nothing}
      ${node.action !== "create" ? html`<uui-tag look="secondary" color=${badge.color}>${badge.label}</uui-tag>` : nothing}
      ${node.kind === "folder" ? html`<span class="muted">${node.fileCount} file(s)</span>` : nothing}
      ${node.kind === "file" && node.action !== "reject" && node.action !== "skip"
        ? html`<span class="muted">${node.mediaTypeName ?? ""} · ${formatMediaBytes(node.sizeBytes ?? 0)}</span>`
        : nothing}
      ${node.existingCopies ? html`<uui-tag look="secondary" color="warning">Identical file exists</uui-tag>` : nothing}
      ${node.reason && node.action !== "create" ? html`<span class="reason">${node.reason}</span>` : nothing}
    `;
    if (node.kind === "file") return html`<div class="node file" role="treeitem">${label}</div>`;
    return html`<details class="node folder" role="treeitem" ?open=${node.children.length <= 20}>
      <summary>${label}</summary>
      <div class="children" role="group">${node.children.map((child) => this.#renderNode(child, take))}</div>
    </details>`;
  }

  #renderRunning() {
    const p = this._progress;
    const percent = p && p.bytesTotal > 0 ? Math.round((p.bytesDone / p.bytesTotal) * 100) : p?.phase === "uploading" ? 0 : undefined;
    return html`
      <section class="running" aria-live="polite">
        <h3>${p ? PHASE_LABELS[p.phase] : PHASE_LABELS.preparing}…</h3>
        <div class="progress" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow=${percent ?? 0}>
          <span style="width:${percent ?? 5}%"></span>
        </div>
        ${p?.phase === "uploading"
          ? html`<p>
              ${p.filesDone.toLocaleString()} of ${p.filesTotal.toLocaleString()} files ·
              ${formatMediaBytes(p.bytesDone)} of ${formatMediaBytes(p.bytesTotal)}
              ${p.filesFailed ? html` · <span class="danger-text">${p.filesFailed} failed</span>` : nothing}
              ${p.filesSkipped ? html` · ${p.filesSkipped} skipped` : nothing}
              · ${p.foldersDone} of ${p.foldersTotal} folders ready
            </p>
            ${p.current ? html`<p class="muted current">${p.current}</p>` : nothing}`
          : nothing}
        <p class="muted">Keep this window open until the import finishes.</p>
      </section>
    `;
  }

  #renderDone() {
    const s = this._status;
    const phase = this._phase ?? "completed";
    const tone = phase === "completed" ? "positive" : phase === "cancelled" ? "default" : "warning";
    return html`
      <section class="done">
        <div class="callout ${tone}">
          <strong>${PHASE_LABELS[phase]}</strong>
          ${phase === "completed" ? html`<span>All files were imported.</span>` : nothing}
          ${phase === "cancelled" ? html`<span>Items already imported stay in the Media Library.</span>` : nothing}
        </div>
        ${s
          ? html`<div class="summary">
              ${this.#stat("Created", s.created)} ${this.#stat("Merged folders", s.reused)} ${this.#stat("Skipped", s.skipped)}
              ${this.#stat("Failed", s.failed, "danger")}
            </div>
            <dl class="facts">
              <div><dt>Destination</dt><dd>${this._destinationKey ? (this._destinationName ?? "Selected folder") : "Media root"}</dd></div>
              <div><dt>Uploaded</dt><dd>${formatMediaBytes(this._result?.bytesUploaded ?? 0)}</dd></div>
              <div><dt>Duration</dt><dd>${formatDuration(this._result?.durationMs ?? 0)}</dd></div>
            </dl>`
          : nothing}
        ${this._failures.length
          ? html`<details class="issues" open>
              <summary>${this._failures.length} item(s) failed</summary>
              <ul>
                ${this._failures.slice(0, MAX_ISSUES).map((f) => html`<li><code>${f.path}</code><span>${f.reason}</span></li>`)}
              </ul>
            </details>`
          : nothing}
        ${this._error ? html`<div class="callout danger">${this._error}</div>` : nothing}
      </section>
    `;
  }

  #renderActions() {
    if (this._step === "running") {
      return html`<uui-button slot="actions" look="secondary" color="danger" label="Cancel import" @click=${() => this.#cancel()}>Cancel import</uui-button>`;
    }
    if (this._step === "done") {
      return html`
        <uui-button slot="actions" look="secondary" label="Download import report" @click=${() => this.#downloadReport()}>
          <uui-icon name="icon-download-alt"></uui-icon> Download report
        </uui-button>
        ${this._failures.length
          ? html`<uui-button slot="actions" look="secondary" label="Retry failed" @click=${() => this.#retry()}>Retry failed</uui-button>`
          : nothing}
        <uui-button slot="actions" look="secondary" label="Close" @click=${() => this.#close()}>Close</uui-button>
        ${this.data?.selectionMode
          ? html`<uui-button slot="actions" look="primary" color="positive" label="Use imported media" @click=${() => this.#useImported()}>
              Use imported media
            </uui-button>`
          : html`<uui-button slot="actions" look="primary" color="positive" label="View imported media" @click=${() => this.#viewImported()}>
              View imported media
            </uui-button>`}
      `;
    }
    const canStart = !!this._plan && !this._planning && this._plan.summary.filesToUpload + this._plan.summary.foldersToCreate > 0;
    return html`
      <uui-button slot="actions" look="secondary" label="Cancel" @click=${() => this.#close()}>Cancel</uui-button>
      <uui-button slot="actions" look="primary" color="positive" label="Start import" ?disabled=${!canStart} @click=${() => this.#start()}>
        ${this._plan ? `Import ${this._plan.summary.filesToUpload.toLocaleString()} file(s)` : "Start import"}
      </uui-button>
    `;
  }

  static override styles = css`
    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }
    .lead {
      margin: 0;
      color: var(--uui-color-text-alt);
    }
    .dropzone {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-layout-1);
      border: 2px dashed var(--uui-color-border-emphasis);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      text-align: center;
    }
    .dropzone.dragging {
      border-color: var(--uui-color-interactive);
      background: var(--uui-color-surface-emphasis);
    }
    .dropzone > uui-icon {
      font-size: 2rem;
    }
    .dropzone p {
      margin: 0;
    }
    .pick {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: var(--uui-size-space-2);
    }
    .button {
      display: inline-flex;
      align-items: center;
      padding: var(--uui-size-space-3) var(--uui-size-space-5);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-interactive);
      color: var(--uui-color-surface);
      font-weight: 700;
      cursor: pointer;
    }
    .button:focus-within {
      outline: 2px solid var(--uui-color-focus);
    }
    .button input {
      position: absolute;
      width: 1px;
      height: 1px;
      opacity: 0;
    }
    .options {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
      gap: var(--uui-size-space-4);
    }
    fieldset {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
      margin: 0;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    legend {
      font-weight: 700;
      padding: 0 var(--uui-size-space-1);
    }
    .destination {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      flex-wrap: wrap;
    }
    .radio {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: flex-start;
      cursor: pointer;
    }
    .radio span {
      display: flex;
      flex-direction: column;
    }
    small,
    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .summary {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(8rem, 1fr));
      gap: var(--uui-size-space-3);
    }
    .stat {
      display: flex;
      flex-direction: column;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .stat span {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    .stat strong {
      font-size: 1.3rem;
      font-variant-numeric: tabular-nums;
    }
    .stat.warning {
      border-color: var(--uui-color-warning);
    }
    .stat.danger {
      border-color: var(--uui-color-danger);
    }
    .callout {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      background: var(--uui-color-surface);
    }
    .callout.warning {
      border-left-color: var(--uui-color-warning);
    }
    .callout.danger {
      border-left-color: var(--uui-color-danger);
    }
    .callout.positive {
      border-left-color: var(--uui-color-positive);
    }
    .preview h3,
    .running h3 {
      margin: 0 0 var(--uui-size-space-3);
    }
    .preview {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }
    .issues ul {
      list-style: none;
      margin: var(--uui-size-space-2) 0 0;
      padding: 0;
      max-height: 14rem;
      overflow: auto;
    }
    .issues li {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-space-1) 0;
      border-bottom: 1px solid var(--uui-color-border);
    }
    .issues code {
      word-break: break-all;
    }
    .issues summary {
      cursor: pointer;
      font-weight: 700;
    }
    .tree {
      max-height: 28rem;
      overflow: auto;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .tree-root {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: center;
      font-weight: 700;
      margin-bottom: var(--uui-size-space-2);
    }
    .node summary,
    .node.file {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      padding: 2px 0;
      flex-wrap: wrap;
    }
    .node summary {
      cursor: pointer;
      list-style: none;
    }
    .children {
      padding-left: var(--uui-size-space-5);
      border-left: 1px dotted var(--uui-color-border);
      margin-left: 7px;
    }
    .node.file {
      padding-left: var(--uui-size-space-1);
    }
    .name {
      word-break: break-word;
    }
    .reason {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-style: italic;
    }
    .progress {
      height: 8px;
      border-radius: 4px;
      background: var(--uui-color-border);
      overflow: hidden;
    }
    .progress span {
      display: block;
      height: 100%;
      background: var(--uui-color-positive);
      transition: width 200ms ease;
    }
    .current {
      word-break: break-all;
    }
    .danger-text {
      color: var(--uui-color-danger);
    }
    .state {
      display: flex;
      gap: var(--uui-size-space-3);
      align-items: center;
    }
    .tree-tools {
      display: flex;
      gap: var(--uui-size-space-2);
      justify-content: flex-end;
    }
    .facts {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
      gap: var(--uui-size-space-3);
      margin: 0;
    }
    .facts dt {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    .facts dd {
      margin: 0;
      font-weight: 700;
    }
    .done {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }
  `;
}

export default UmbfyMediaOrderFolderImportModalElement;
export { UmbfyMediaOrderFolderImportModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-folder-import-modal": UmbfyMediaOrderFolderImportModalElement;
  }
}
