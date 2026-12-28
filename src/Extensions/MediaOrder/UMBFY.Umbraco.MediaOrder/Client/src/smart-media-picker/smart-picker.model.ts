import type { FileConflictPolicy, FolderConflictPolicy } from "../api/media-order-api.js";

/**
 * Smart Media Picker logic that does not touch the DOM or the network: configuration, file checks, destination
 * patterns and how uploaded media join the selection. Values are native Umbraco.MediaPicker3 entries.
 */

export interface MediaPickerEntry {
  key: string;
  mediaKey: string;
  mediaTypeAlias: string;
  focalPoint: { left: number; top: number } | null;
  crops: Array<{ alias: string; width: number; height: number; label?: string; coordinates?: unknown }>;
}

export interface UploadedMedia {
  mediaKey: string;
  mediaTypeAlias: string;
  mediaTypeKey?: string | null;
  name: string;
}

export interface SmartPickerConfig {
  // Native Umbraco.MediaPicker3 settings.
  multiple: boolean;
  min: number;
  max: number;
  allowedMediaTypeKeys?: string[];
  startNodeKey?: string;
  focalPointEnabled: boolean;
  crops: MediaPickerEntry["crops"];
  // Smart Media Picker settings.
  allowBrowse: boolean;
  allowUploadFiles: boolean;
  allowUploadFolder: boolean;
  allowDragDrop: boolean;
  allowedExtensions: string[];
  maxFileSizeBytes: number;
  maxFilesPerUpload: number;
  destinationKey: string | null;
  destinationPattern: string;
  allowChooseDestination: boolean;
  includeRootFolder: boolean;
  folderConflict: FolderConflictPolicy;
  fileConflict: FileConflictPolicy;
  autoSelect: boolean;
  showDetails: boolean;
}

type ConfigReader = (alias: string) => unknown;

const toBool = (value: unknown, fallback: boolean) =>
  value === undefined || value === null || value === "" ? fallback : value === true || value === "true" || value === 1 || value === "1";

const toInt = (value: unknown, fallback: number) => {
  const n = typeof value === "number" ? value : Number.parseInt(String(value ?? ""), 10);
  return Number.isFinite(n) && n >= 0 ? n : fallback;
};

export function parseExtensions(value: unknown): string[] {
  if (Array.isArray(value)) return parseExtensions(value.join(","));
  return String(value ?? "")
    .split(/[\s,;]+/)
    .map((e) => e.trim().replace(/^\./, "").toLowerCase())
    .filter((e) => /^[a-z0-9]{1,10}$/.test(e));
}

export function parseConfig(read: ConfigReader): SmartPickerConfig {
  const limit = (read("validationLimit") ?? {}) as { min?: number; max?: number };
  const filter = String(read("filter") ?? "");
  const startNode = String(read("startNodeId") ?? "");
  const destination = String(read("uploadFolder") ?? "").split(",")[0]?.trim() || null;
  const folderConflict = String(read("folderConflict") ?? "merge") as FolderConflictPolicy;
  const fileConflict = String(read("fileConflict") ?? "rename") as FileConflictPolicy;
  const multiple = toBool(read("multiple"), false);
  const max = typeof limit.max === "number" && limit.max > 0 && Number.isFinite(limit.max) ? limit.max : Infinity;
  return {
    multiple,
    min: typeof limit.min === "number" && limit.min > 0 ? limit.min : 0,
    max: multiple ? max : 1,
    allowedMediaTypeKeys: filter ? filter.split(",").map((k) => k.trim()).filter(Boolean) : undefined,
    startNodeKey: startNode || undefined,
    focalPointEnabled: toBool(read("enableLocalFocalPoint"), false),
    crops: (read("crops") as MediaPickerEntry["crops"]) ?? [],
    allowBrowse: toBool(read("allowBrowse"), true),
    allowUploadFiles: toBool(read("allowUploadFiles"), true),
    allowUploadFolder: toBool(read("allowUploadFolder"), true),
    allowDragDrop: toBool(read("allowDragDrop"), true),
    allowedExtensions: parseExtensions(read("allowedExtensions")),
    maxFileSizeBytes: toInt(read("maxFileSizeMb"), 0) * 1024 * 1024,
    maxFilesPerUpload: toInt(read("maxFilesPerUpload"), 0),
    destinationKey: destination,
    destinationPattern: String(read("uploadFolderPattern") ?? "").trim(),
    allowChooseDestination: toBool(read("allowChooseDestination"), true),
    includeRootFolder: toBool(read("includeRootFolder"), true),
    folderConflict: ["merge", "rename", "skip"].includes(folderConflict) ? folderConflict : "merge",
    fileConflict: ["rename", "keepBoth", "skip"].includes(fileConflict) ? fileConflict : "rename",
    autoSelect: toBool(read("autoSelectUploads"), true),
    showDetails: toBool(read("showDetails"), true),
  };
}

export interface DestinationContext {
  contentKey?: string | null;
  isNew?: boolean;
  now?: Date;
}

export interface ResolvedPattern {
  segments: string[];
  /** True when the pattern needed a content key that does not exist yet (unsaved content). */
  usedFallback: boolean;
}

/**
 * Turns "Products/{ContentKey}" into folder names. Tokens: {ContentKey}, {Year}, {Month}. Unknown tokens and empty
 * segments are dropped. When {ContentKey} is needed but the content is unsaved, no segments are returned so the
 * upload goes to the base folder (never a folder keyed to an identity that may not survive).
 */
export function resolvePattern(pattern: string, context: DestinationContext = {}): ResolvedPattern {
  const now = context.now ?? new Date();
  const raw = pattern.split("/").map((s) => s.trim()).filter(Boolean);
  if (!raw.length) return { segments: [], usedFallback: false };
  const needsKey = raw.some((s) => /\{ContentKey\}/i.test(s));
  if (needsKey && (!context.contentKey || context.isNew)) return { segments: [], usedFallback: true };

  const segments = raw
    .map((s) =>
      s
        .replace(/\{ContentKey\}/gi, context.contentKey ?? "")
        .replace(/\{Year\}/gi, String(now.getFullYear()))
        .replace(/\{Month\}/gi, String(now.getMonth() + 1).padStart(2, "0"))
        .replace(/\{[^}]*\}/g, "")
        .trim(),
    )
    .filter((s) => s && s !== "." && s !== "..");
  return { segments: segments.slice(0, 5), usedFallback: false };
}

export interface FileCheck {
  accepted: File[];
  rejected: Array<{ name: string; reason: string }>;
}

function extensionOf(name: string) {
  const dot = name.lastIndexOf(".");
  return dot > 0 ? name.slice(dot + 1).toLowerCase() : "";
}

function formatMb(bytes: number) {
  return `${Math.round((bytes / 1024 / 1024) * 10) / 10} MB`;
}

/** Property-level checks before anything is uploaded. The server still applies the site's own upload rules. */
export function checkFiles(files: File[], config: SmartPickerConfig): FileCheck {
  const accepted: File[] = [];
  const rejected: FileCheck["rejected"] = [];
  for (const file of files) {
    const ext = extensionOf(file.name);
    if (config.allowedExtensions.length && !config.allowedExtensions.includes(ext)) {
      rejected.push({ name: file.name, reason: `.${ext || "?"} files are not accepted by this property` });
    } else if (config.maxFileSizeBytes > 0 && file.size > config.maxFileSizeBytes) {
      rejected.push({ name: file.name, reason: `Larger than ${formatMb(config.maxFileSizeBytes)}` });
    } else if (file.size === 0) {
      rejected.push({ name: file.name, reason: "The file is empty" });
    } else {
      accepted.push(file);
    }
  }
  return { accepted, rejected };
}

/** How many more items the property can take (Infinity when unlimited). */
export function remainingCapacity(current: MediaPickerEntry[], config: SmartPickerConfig): number {
  return config.multiple ? Math.max(0, config.max - current.length) : 1;
}

export interface MergeResult {
  value: MediaPickerEntry[];
  added: UploadedMedia[];
  notSelected: Array<{ name: string; reason: string }>;
}

/** A native Media Picker entry; crops start empty and use the data type's crop definitions, as the native picker does. */
export function newEntry(media: UploadedMedia, key: () => string): MediaPickerEntry {
  return {
    key: key(),
    mediaKey: media.mediaKey,
    mediaTypeAlias: media.mediaTypeAlias,
    focalPoint: null,
    crops: [],
  };
}

/**
 * Adds uploaded media to the selection. Multiple: keep what was selected, append in upload order, drop duplicates,
 * honour accepted types and the maximum, and report every item that was not added. Single: select only when exactly
 * one eligible item was uploaded (never an arbitrary one).
 */
export function mergeSelection(
  current: MediaPickerEntry[],
  uploaded: UploadedMedia[],
  config: SmartPickerConfig,
  key: () => string,
): MergeResult {
  const notSelected: MergeResult["notSelected"] = [];
  const present = new Set(current.map((e) => e.mediaKey));
  const eligible: UploadedMedia[] = [];
  for (const media of uploaded) {
    if (present.has(media.mediaKey)) {
      notSelected.push({ name: media.name, reason: "Already selected" });
    } else if (config.allowedMediaTypeKeys?.length && media.mediaTypeKey && !config.allowedMediaTypeKeys.includes(media.mediaTypeKey)) {
      notSelected.push({ name: media.name, reason: "This media type is not accepted by the property" });
    } else {
      present.add(media.mediaKey);
      eligible.push(media);
    }
  }

  if (!config.multiple) {
    if (eligible.length === 1) {
      return { value: [newEntry(eligible[0], key)], added: eligible, notSelected };
    }
    for (const media of eligible) {
      notSelected.push({ name: media.name, reason: "This property holds one item; choose which one with Browse media" });
    }
    return { value: current, added: [], notSelected };
  }

  const capacity = remainingCapacity(current, config);
  const added = eligible.slice(0, capacity);
  for (const media of eligible.slice(capacity)) {
    notSelected.push({ name: media.name, reason: `The property holds at most ${config.max} item(s)` });
  }
  return { value: [...current, ...added.map((m) => newEntry(m, key))], added, notSelected };
}
