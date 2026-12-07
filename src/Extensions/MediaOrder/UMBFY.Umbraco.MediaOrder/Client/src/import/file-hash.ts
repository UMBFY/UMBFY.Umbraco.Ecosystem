import type { SelectedFile } from "./folder-selection.js";

export interface HashOptions {
  /** Files larger than this are not hashed (each hash reads the whole file into memory once). */
  maxFileBytes?: number;
  /** Stop hashing once this many bytes have been read in total. */
  maxTotalBytes?: number;
  onProgress?: (done: number, total: number) => void;
  signal?: AbortSignal;
}

export const DEFAULT_HASH_LIMITS = { maxFileBytes: 25 * 1024 * 1024, maxTotalBytes: 300 * 1024 * 1024 };

export function canHash(): boolean {
  return typeof crypto !== "undefined" && !!crypto.subtle && typeof crypto.subtle.digest === "function";
}

function readBytes(file: File): Promise<ArrayBuffer> {
  if (typeof file.arrayBuffer === "function") return file.arrayBuffer();
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as ArrayBuffer);
    reader.onerror = () => reject(reader.error);
    reader.readAsArrayBuffer(file);
  });
}

export function toHex(buffer: ArrayBuffer): string {
  return Array.from(new Uint8Array(buffer), (b) => b.toString(16).padStart(2, "0")).join("");
}

/**
 * SHA-256 of the selected files, one at a time so at most one file is held in memory. Files over the limits are
 * skipped (no hash = no duplicate hint for that file). Hashes are only a hint for the editor; the server never trusts
 * them for anything else.
 */
export async function hashFiles(files: SelectedFile[], options: HashOptions = {}): Promise<Map<string, string>> {
  const result = new Map<string, string>();
  if (!canHash()) return result;
  const maxFile = options.maxFileBytes ?? DEFAULT_HASH_LIMITS.maxFileBytes;
  let budget = options.maxTotalBytes ?? DEFAULT_HASH_LIMITS.maxTotalBytes;
  const candidates = files.filter((f) => f.file.size > 0 && f.file.size <= maxFile);

  let done = 0;
  for (const item of candidates) {
    if (options.signal?.aborted || item.file.size > budget) break;
    try {
      const digest = await crypto.subtle.digest("SHA-256", new Uint8Array(await readBytes(item.file)));
      result.set(item.clientItemId, toHex(digest));
      budget -= item.file.size;
    } catch {
      // Unreadable file (moved or permission): the upload will report it.
    }
    done += 1;
    options.onProgress?.(done, candidates.length);
  }
  return result;
}

/** Number of distinct folders implied by the selected relative paths (folders without files are not visible). */
export function countFolders(files: SelectedFile[]): number {
  const folders = new Set<string>();
  for (const f of files) {
    const parts = f.relativePath.split("/");
    for (let i = 1; i < parts.length; i++) folders.add(parts.slice(0, i).join("/").toLowerCase());
  }
  return folders.size;
}
