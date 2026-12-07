import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { TemporaryFileStatus, UmbTemporaryFileManager } from "@umbraco-cms/backoffice/temporary-file";
import type { AuthConfig } from "../api/media-order-api.js";
import {
  cancelImport,
  completeImport,
  createImportFolders,
  importFile,
  startImport,
} from "../api/media-order-api.js";
import { newOperationKey, type ImportRunnerDeps } from "./import-runner.js";

/** Chrome sends a folder-picked file's relative path as the multipart name, which Umbraco rejects; re-wrap it. */
export function bareFile(file: File): File {
  const name = file.name.split(/[\\/]/).pop() || file.name;
  return new File([file], name, { type: file.type, lastModified: file.lastModified });
}

/**
 * The one upload path used by Smart Folder Import and the Smart Media Picker: each file goes through Umbraco's
 * temporary-file API (site upload rules and size limits apply), then the import API turns it into media.
 */
export function createImportTransport(host: UmbControllerHost, getAuth: () => Promise<AuthConfig>): ImportRunnerDeps {
  const tempFiles = new UmbTemporaryFileManager(host);
  return {
    start: (request) => startImport(getAuth, request),
    createFolders: (op) => createImportFolders(getAuth, op),
    importFile: (op, id, tmp) => importFile(getAuth, op, id, tmp),
    complete: (op, failures) => completeImport(getAuth, op, failures),
    cancel: (op) => cancelImport(getAuth, op),
    upload: async (file, signal, onProgress) => {
      const abortController = new AbortController();
      const onAbort = () => abortController.abort();
      signal.addEventListener("abort", onAbort);
      try {
        const result = await tempFiles.uploadOne({
          file: bareFile(file),
          temporaryUnique: newOperationKey(),
          abortController,
          onProgress: (percent: number) => onProgress((percent / 100) * file.size),
        });
        if (signal.aborted || result.status === TemporaryFileStatus.CANCELLED) {
          throw Object.assign(new Error("Cancelled"), { name: "AbortError" });
        }
        if (result.status !== TemporaryFileStatus.SUCCESS) {
          throw Object.assign(new Error("Upload failed"), {
            userMessage: "The file was rejected by the server (type or size not allowed) or the connection dropped.",
          });
        }
        return result.temporaryUnique;
      } finally {
        signal.removeEventListener("abort", onAbort);
      }
    },
  };
}
