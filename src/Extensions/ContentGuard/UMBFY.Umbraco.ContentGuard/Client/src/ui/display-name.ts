/** Shared editor-facing display-name helper. Never returns a raw GUID. */
const GUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;

export function isGuidLike(value: string | null | undefined): boolean {
  if (!value) {
    return false;
  }
  return GUID_PATTERN.test(value.trim());
}

export function resolveEditorDisplayName(
  candidates: Array<string | null | undefined>,
  fallback: string,
): string {
  for (const candidate of candidates) {
    if (!candidate) {
      continue;
    }
    const trimmed = candidate.trim();
    if (!trimmed || isGuidLike(trimmed)) {
      continue;
    }
    return trimmed;
  }
  return fallback;
}
