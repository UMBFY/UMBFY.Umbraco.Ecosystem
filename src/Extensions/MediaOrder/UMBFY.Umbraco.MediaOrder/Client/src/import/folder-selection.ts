/** A file picked for import, with its path relative to the selection (including the selected folder's name). */
export interface SelectedFile {
  clientItemId: string;
  relativePath: string;
  file: File;
}

export interface FolderSelection {
  files: SelectedFile[];
  rootNames: string[];
  totalBytes: number;
  /** True when the browser gave folder paths (folder picker or folder drop). */
  hasHierarchy: boolean;
}

/** True when the browser can pick whole folders (`<input webkitdirectory>`). */
export function supportsFolderPicker(): boolean {
  if (typeof document === "undefined") return false;
  const input = document.createElement("input");
  return "webkitdirectory" in input;
}

let counter = 0;
function nextId(): string {
  counter += 1;
  return `f${counter.toString(36)}-${Math.random().toString(36).slice(2, 8)}`;
}

export function buildSelection(entries: Array<{ relativePath: string; file: File }>): FolderSelection {
  const files: SelectedFile[] = [];
  const roots = new Set<string>();
  let totalBytes = 0;
  let hasHierarchy = false;

  for (const entry of entries) {
    const path = entry.relativePath.replace(/\\/g, "/").replace(/^\/+/, "");
    if (!path) continue;
    const segments = path.split("/");
    if (segments.length > 1) {
      hasHierarchy = true;
      roots.add(segments[0]);
    }
    files.push({ clientItemId: nextId(), relativePath: path, file: entry.file });
    totalBytes += entry.file.size;
  }

  files.sort((a, b) => a.relativePath.localeCompare(b.relativePath, undefined, { numeric: true }));
  return { files, rootNames: [...roots], totalBytes, hasHierarchy };
}

/** Files from `<input type="file" webkitdirectory>` (or a plain multi-file input as a fallback). */
export function selectionFromInput(fileList: FileList | File[]): FolderSelection {
  return buildSelection(
    Array.from(fileList).map((file) => ({
      relativePath: (file as File & { webkitRelativePath?: string }).webkitRelativePath || file.name,
      file,
    })),
  );
}

type Entry = {
  isFile: boolean;
  isDirectory: boolean;
  name: string;
  fullPath: string;
  file?: (success: (file: File) => void, error?: (err: unknown) => void) => void;
  createReader?: () => { readEntries: (success: (entries: Entry[]) => void, error?: (err: unknown) => void) => void };
};

async function readAllEntries(directory: Entry): Promise<Entry[]> {
  const reader = directory.createReader!();
  const all: Entry[] = [];
  // readEntries returns at most ~100 entries per call; keep reading until it returns none.
  for (;;) {
    const batch = await new Promise<Entry[]>((resolve, reject) => reader.readEntries(resolve, reject));
    if (!batch.length) break;
    all.push(...batch);
  }
  return all;
}

async function walk(entry: Entry, out: Array<{ relativePath: string; file: File }>, limit: number) {
  if (out.length >= limit) return;
  if (entry.isFile && entry.file) {
    const file = await new Promise<File>((resolve, reject) => entry.file!(resolve, reject));
    out.push({ relativePath: entry.fullPath.replace(/^\/+/, ""), file });
    return;
  }
  if (entry.isDirectory) {
    for (const child of await readAllEntries(entry)) {
      await walk(child, out, limit);
    }
  }
}

/**
 * Files from a drag-and-drop, walking dropped folders. `limit` stops walking huge trees early (the plan then reports
 * that the selection is too large instead of the browser freezing).
 */
export async function selectionFromDrop(dataTransfer: DataTransfer, limit = 20000): Promise<FolderSelection> {
  const items = Array.from(dataTransfer.items ?? []);
  const entries: Entry[] = [];
  for (const item of items) {
    const entry = (item as unknown as { webkitGetAsEntry?: () => unknown }).webkitGetAsEntry?.();
    if (entry) entries.push(entry as Entry);
  }

  if (!entries.length) {
    return selectionFromInput(Array.from(dataTransfer.files ?? []));
  }

  const out: Array<{ relativePath: string; file: File }> = [];
  for (const entry of entries) {
    await walk(entry, out, limit);
  }
  return buildSelection(out);
}
