import type {
  MediaImportItemResultDto,
  MediaImportPlanDto,
  MediaImportPlanRequestDto,
  MediaImportStatusDto,
} from "../api/media-order-api.js";
import type { SelectedFile } from "./folder-selection.js";

export type ImportPhase =
  | "preparing"
  | "validating"
  | "creatingFolders"
  | "uploading"
  | "finalizing"
  | "completed"
  | "completedWithErrors"
  | "cancelled"
  | "failed";

export const PHASE_LABELS: Record<ImportPhase, string> = {
  preparing: "Preparing",
  validating: "Validating",
  creatingFolders: "Creating folders",
  uploading: "Uploading files",
  finalizing: "Finalizing",
  completed: "Completed",
  completedWithErrors: "Completed with errors",
  cancelled: "Cancelled",
  failed: "Import failed",
};

export interface ImportProgress {
  phase: ImportPhase;
  filesTotal: number;
  filesDone: number;
  filesFailed: number;
  bytesTotal: number;
  bytesDone: number;
  filesSkipped: number;
  foldersDone: number;
  foldersTotal: number;
  current?: string;
  message?: string;
}

export interface ImportFailure {
  clientItemId: string;
  path: string;
  reason: string;
}

/** Everything the runner needs from the outside world (API calls and the temporary-file upload). */
export interface ImportRunnerDeps {
  start(request: MediaImportPlanRequestDto): Promise<MediaImportPlanDto>;
  createFolders(operationKey: string): Promise<MediaImportItemResultDto[]>;
  /** Uploads to Umbraco's temporary-file API; resolves with the temporary file id, or throws. */
  upload(file: File, signal: AbortSignal, onProgress: (loadedBytes: number) => void): Promise<string>;
  importFile(operationKey: string, clientItemId: string, temporaryFileId: string): Promise<MediaImportItemResultDto>;
  complete(operationKey: string, failures: Array<{ clientItemId: string; reason?: string }>): Promise<MediaImportStatusDto>;
  cancel(operationKey: string): Promise<MediaImportStatusDto>;
}

export interface ImportResult {
  status?: MediaImportStatusDto;
  phase: ImportPhase;
  failures: ImportFailure[];
  createdKeys: string[];
  /** Created media per selected file, in the order the files finished. */
  created: Array<{ clientItemId: string; mediaKey: string }>;
  /** Bytes of the files that became media. */
  bytesUploaded: number;
  durationMs: number;
}

function messageOf(error: unknown, fallback: string): string {
  const err = error as { userMessage?: string; name?: string; status?: number } | undefined;
  if (err?.name === "AbortError") return "Cancelled";
  if (err?.userMessage) return err.userMessage;
  if (err?.status === 413) return "The file is larger than the server accepts.";
  if (err?.status === 400) return "The server rejected the file (type or size not allowed).";
  return fallback;
}

/**
 * Runs one Smart Folder Import: records the plan, creates folders, uploads files with bounded concurrency, then
 * finalises. Cancel stops new uploads and aborts the ones in flight. Retry re-runs only failed files under the same
 * operation, so items that already succeeded are never created twice.
 */
export class ImportRunner {
  #deps: ImportRunnerDeps;
  #concurrency: number;
  #onProgress: (progress: ImportProgress) => void;
  #abort = new AbortController();
  #progress: ImportProgress = {
    phase: "preparing",
    filesTotal: 0,
    filesDone: 0,
    filesFailed: 0,
    bytesTotal: 0,
    bytesDone: 0,
    filesSkipped: 0,
    foldersDone: 0,
    foldersTotal: 0,
  };
  #startedAt = 0;
  #bytesUploaded = 0;
  #failures = new Map<string, ImportFailure>();
  #created: string[] = [];
  #createdItems: Array<{ clientItemId: string; mediaKey: string }> = [];
  #operationKey?: string;
  #cancelled = false;

  constructor(deps: ImportRunnerDeps, concurrency: number, onProgress: (progress: ImportProgress) => void) {
    this.#deps = deps;
    this.#concurrency = Math.min(8, Math.max(1, concurrency));
    this.#onProgress = onProgress;
  }

  get operationKey() {
    return this.#operationKey;
  }

  #emit(patch: Partial<ImportProgress>) {
    this.#progress = { ...this.#progress, ...patch };
    this.#onProgress(this.#progress);
  }

  async run(request: MediaImportPlanRequestDto, files: SelectedFile[]): Promise<ImportResult> {
    this.#operationKey = request.operationKey;
    this.#startedAt = Date.now();
    try {
      this.#emit({ phase: "validating" });
      const plan = await this.#deps.start(request);
      this.#emit({
        filesSkipped: plan.files.filter((f) => !["create", "rename", "keepBoth"].includes(f.action)).length,
        foldersTotal: plan.folders.filter((f) => f.action !== "skip" && f.action !== "reject").length,
      });
      const uploads = new Set(
        plan.files.filter((f) => ["create", "rename", "keepBoth"].includes(f.action)).map((f) => f.clientItemId),
      );
      const queue = files.filter((f) => uploads.has(f.clientItemId));
      const paths = new Map(plan.files.map((f) => [f.clientItemId, f.path]));

      if (this.#cancelled) return this.#finish(plan.operationKey);

      this.#emit({ phase: "creatingFolders" });
      const folderResults = await this.#deps.createFolders(plan.operationKey);
      this.#emit({ foldersDone: folderResults.filter((r) => r.status === "Created" || r.status === "Reused").length });
      const failedFolders = folderResults.filter((r) => r.status === "Failed");
      for (const folder of failedFolders) {
        const path = plan.folders.find((f) => f.clientItemId === folder.clientItemId)?.path ?? folder.clientItemId;
        this.#failures.set(folder.clientItemId, { clientItemId: folder.clientItemId, path, reason: folder.detail ?? "Folder could not be created" });
      }

      await this.#upload(plan.operationKey, queue, paths);
      return await this.#finish(plan.operationKey);
    } catch (error) {
      if (this.#cancelled && this.#operationKey) return this.#finish(this.#operationKey);
      this.#emit({ phase: "failed", message: messageOf(error, "The import could not be started.") });
      return {
        phase: "failed",
        failures: [...this.#failures.values()],
        createdKeys: this.#created,
        created: this.#createdItems,
        bytesUploaded: this.#bytesUploaded,
        durationMs: Date.now() - this.#startedAt,
      };
    }
  }

  /** Re-uploads only the files that failed, under the same operation. */
  async retry(files: SelectedFile[]): Promise<ImportResult> {
    const operationKey = this.#operationKey;
    if (!operationKey) throw new Error("Nothing to retry.");
    const retryIds = new Set(this.#failures.keys());
    const queue = files.filter((f) => retryIds.has(f.clientItemId));
    const paths = new Map(queue.map((f) => [f.clientItemId, f.relativePath]));
    this.#abort = new AbortController();
    this.#cancelled = false;
    this.#startedAt = Date.now();
    queue.forEach((f) => this.#failures.delete(f.clientItemId));
    this.#emit({ filesFailed: this.#failures.size, current: undefined, message: undefined });

    // Folders first: a failed folder may now succeed and unblock its files.
    this.#emit({ phase: "creatingFolders" });
    try {
      const folders = await this.#deps.createFolders(operationKey);
      for (const id of [...this.#failures.keys()]) {
        if (folders.some((f) => f.clientItemId === id && f.status !== "Failed")) this.#failures.delete(id);
      }
    } catch (error) {
      this.#emit({ message: messageOf(error, "Folders could not be created.") });
    }

    await this.#upload(operationKey, queue, paths);
    return this.#finish(operationKey);
  }

  async cancel() {
    this.#cancelled = true;
    this.#abort.abort();
    if (this.#operationKey) {
      try {
        await this.#deps.cancel(this.#operationKey);
      } catch {
        // The import may not have started on the server yet.
      }
    }
  }

  async #upload(operationKey: string, queue: SelectedFile[], paths: Map<string, string>) {
    const bytesTotal = queue.reduce((sum, f) => sum + f.file.size, 0);
    this.#emit({ phase: "uploading", filesTotal: queue.length, filesDone: 0, bytesTotal, bytesDone: 0 });
    const inFlight = new Map<string, number>();
    let completedBytes = 0;
    let done = 0;
    let index = 0;

    const reportBytes = () => {
      let partial = 0;
      inFlight.forEach((value) => (partial += value));
      this.#emit({ bytesDone: Math.min(bytesTotal, completedBytes + partial) });
    };

    const worker = async () => {
      while (!this.#cancelled) {
        const item = queue[index++];
        if (!item) return;
        inFlight.set(item.clientItemId, 0);
        this.#emit({ current: item.relativePath });
        try {
          const temporaryFileId = await this.#deps.upload(item.file, this.#abort.signal, (loaded) => {
            inFlight.set(item.clientItemId, loaded);
            reportBytes();
          });
          const result = await this.#deps.importFile(operationKey, item.clientItemId, temporaryFileId);
          if (result.status === "Failed") {
            this.#failures.set(item.clientItemId, {
              clientItemId: item.clientItemId,
              path: paths.get(item.clientItemId) ?? item.relativePath,
              reason: result.detail ?? "The media item could not be created.",
            });
          } else if (result.mediaKey) {
            this.#created.push(result.mediaKey);
            this.#createdItems.push({ clientItemId: item.clientItemId, mediaKey: result.mediaKey });
            this.#bytesUploaded += item.file.size;
          }
        } catch (error) {
          if (this.#cancelled) return;
          this.#failures.set(item.clientItemId, {
            clientItemId: item.clientItemId,
            path: paths.get(item.clientItemId) ?? item.relativePath,
            reason: messageOf(error, "The upload failed. Check your connection and retry."),
          });
        } finally {
          inFlight.delete(item.clientItemId);
          completedBytes += item.file.size;
          done += 1;
          this.#emit({ filesDone: done, filesFailed: this.#failures.size });
          reportBytes();
        }
      }
    };

    await Promise.all(Array.from({ length: Math.min(this.#concurrency, queue.length) }, () => worker()));
  }

  async #finish(operationKey: string): Promise<ImportResult> {
    this.#emit({ phase: "finalizing", current: undefined });
    const failures = [...this.#failures.values()].map((f) => ({ clientItemId: f.clientItemId, reason: f.reason }));
    let status: MediaImportStatusDto | undefined;
    try {
      status = await this.#deps.complete(operationKey, failures);
    } catch (error) {
      this.#emit({ message: messageOf(error, "The import summary could not be saved.") });
    }

    const phase: ImportPhase = this.#cancelled || status?.status === "Cancelled"
      ? "cancelled"
      : this.#failures.size > 0 || status?.status === "CompletedWithErrors"
        ? "completedWithErrors"
        : "completed";
    this.#emit({ phase, filesFailed: this.#failures.size });
    return {
      status,
      phase,
      failures: [...this.#failures.values()],
      createdKeys: this.#created,
      created: this.#createdItems,
      bytesUploaded: this.#bytesUploaded,
      durationMs: Date.now() - this.#startedAt,
    };
  }
}

export function newOperationKey(): string {
  if (typeof crypto !== "undefined" && "randomUUID" in crypto) return crypto.randomUUID();
  return "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    return (c === "x" ? r : (r & 0x3) | 0x8).toString(16);
  });
}
