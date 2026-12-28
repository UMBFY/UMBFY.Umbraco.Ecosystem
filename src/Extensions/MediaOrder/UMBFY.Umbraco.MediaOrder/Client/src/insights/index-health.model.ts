import type { MediaIndexHealthDto } from "../api/media-order-api.js";

export type HealthTone = "positive" | "warning" | "danger" | "default";

export interface IndexHealthSummary {
  tone: HealthTone;
  title: string;
  text: string;
  /** 0–100 while a rebuild is running, otherwise undefined. */
  progress?: number;
}

export function summariseIndexHealth(index: MediaIndexHealthDto | undefined): IndexHealthSummary {
  if (!index) {
    return { tone: "default", title: "Index status unavailable", text: "The index status could not be loaded." };
  }
  if (!index.enabled) {
    return {
      tone: "default",
      title: "Indexing is turned off",
      text: "Collections, duplicates and insights need the metadata index. Enable MetadataIndexing in the Media Order settings.",
    };
  }
  if (index.rebuildState === "Running") {
    const progress = index.total > 0 ? Math.min(100, Math.round((index.processed / index.total) * 100)) : undefined;
    return {
      tone: "warning",
      title: "Building the index",
      text:
        index.total > 0
          ? `${index.processed.toLocaleString()} of ${index.total.toLocaleString()} media items checked. Figures fill in as it runs.`
          : "Reading the media library. Figures fill in as it runs.",
      progress,
    };
  }
  if (index.rebuildState === "Pending") {
    return {
      tone: "warning",
      title: "Index build queued",
      text: "The background job starts within a minute on the scheduling server.",
    };
  }
  if (index.failed > 0) {
    return {
      tone: "danger",
      title: `${index.failed.toLocaleString()} file(s) could not be read`,
      text: "These files may be missing from storage. Open “Needs attention” to review them.",
    };
  }
  if (index.hashPending > 0) {
    return {
      tone: "warning",
      title: "Fingerprinting files",
      text: `${index.hashPending.toLocaleString()} file(s) are waiting to be fingerprinted for duplicate detection.`,
    };
  }
  return { tone: "positive", title: "Index is up to date", text: "Every media item you can access is indexed." };
}

export function formatRelative(iso: string | null | undefined, now: Date = new Date()): string {
  if (!iso) return "never";
  const then = new Date(iso);
  const seconds = Math.round((now.getTime() - then.getTime()) / 1000);
  if (Number.isNaN(seconds)) return "unknown";
  if (seconds < 60) return "just now";
  const minutes = Math.round(seconds / 60);
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 48) return `${hours} h ago`;
  return then.toLocaleDateString();
}

/** Width (0–100) of a bar relative to the largest value, never 0 for non-zero values. */
export function barWidth(value: number, max: number): number {
  if (max <= 0 || value <= 0) return 0;
  return Math.max(2, Math.round((value / max) * 100));
}
