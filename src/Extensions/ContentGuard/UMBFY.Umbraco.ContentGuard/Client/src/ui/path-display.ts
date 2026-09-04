/** Shared helpers for editor-facing dependency reference labels. */
const TECHNICAL_PATH_PATTERN = /item\s*\(\d+\)/i;

export function isTechnicalPathLabel(value: string | null | undefined): boolean {
  if (!value) {
    return false;
  }
  return TECHNICAL_PATH_PATTERN.test(value) || value.includes("[");
}

export function resolveReferenceLabel(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const trimmed = value.trim();
  if (!trimmed || isTechnicalPathLabel(trimmed)) {
    return null;
  }
  return trimmed;
}
