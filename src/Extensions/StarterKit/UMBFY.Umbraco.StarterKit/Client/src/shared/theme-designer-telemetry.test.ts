import { afterEach, describe, expect, it, vi } from "vitest";
import {
  checklistProgress,
  THEME_DESIGNER_TELEMETRY_EVENT,
  trackThemeDesigner,
} from "./theme-designer-telemetry.js";

describe("theme-designer-telemetry", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("reports checklist progress", () => {
    expect(checklistProgress([{ done: true }, { done: false }, { done: true }])).toEqual({
      done: 2,
      total: 3,
      complete: false,
    });
    expect(checklistProgress([{ done: true }, { done: true }])).toEqual({
      done: 2,
      total: 2,
      complete: true,
    });
  });

  it("dispatches umbfy:theme-designer CustomEvent", () => {
    const spy = vi.fn();
    window.addEventListener(THEME_DESIGNER_TELEMETRY_EVENT, spy as EventListener);
    trackThemeDesigner({ action: "mode", mode: "all" });
    window.removeEventListener(THEME_DESIGNER_TELEMETRY_EVENT, spy as EventListener);
    expect(spy).toHaveBeenCalledOnce();
    const event = spy.mock.calls[0][0] as CustomEvent;
    expect(event.type).toBe(THEME_DESIGNER_TELEMETRY_EVENT);
    expect(event.detail).toEqual({ action: "mode", mode: "all" });
  });
});
