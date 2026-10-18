/**
 * Theme Designer product telemetry (Phase E).
 *
 * Fires `umbfy:theme-designer` CustomEvents on `window` so host apps / Hub analytics
 * can subscribe without the designer depending on a specific analytics SDK.
 *
 * Events are opt-in for consumers; the designer never phones home by itself.
 */

export const THEME_DESIGNER_TELEMETRY_EVENT = "umbfy:theme-designer";

export type ThemeDesignerTelemetryAction =
  | "mode"
  | "section"
  | "checklist-dismiss"
  | "checklist-complete"
  | "preview-device";

export type ThemeDesignerTelemetryDetail = {
  action: ThemeDesignerTelemetryAction;
  /** Essentials vs All settings at the time of the event. */
  mode: "essentials" | "all";
  /** Section id when action is section; otherwise omitted. */
  section?: string;
  /** Device id when action is preview-device. */
  device?: string;
  /** Checklist done-count / total when relevant. */
  checklistDone?: number;
  checklistTotal?: number;
};

/** Snapshot helpers for checklist progress. */
export function checklistProgress(items: ReadonlyArray<{ done: boolean }>): {
  done: number;
  total: number;
  complete: boolean;
} {
  const total = items.length;
  const done = items.filter((i) => i.done).length;
  return { done, total, complete: total > 0 && done === total };
}

/**
 * Emit a Theme Designer telemetry event. Safe in SSR / private mode (no throw).
 */
export function trackThemeDesigner(detail: ThemeDesignerTelemetryDetail): void {
  try {
    const target = globalThis.window;
    if (!target?.dispatchEvent) return;
    target.dispatchEvent(
      new CustomEvent(THEME_DESIGNER_TELEMETRY_EVENT, {
        detail,
        bubbles: true,
      }),
    );
  } catch {
    /* ignore */
  }
}
