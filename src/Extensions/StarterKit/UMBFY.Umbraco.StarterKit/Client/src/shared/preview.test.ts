import { describe, expect, it, vi } from "vitest";
import {
  clampEditorRatio,
  componentSlug,
  debounce,
  loadEditorPanelRatio,
  parsePreviewMessage,
  postToPreview,
  PREVIEW_DEVICE_WIDTH,
  PREVIEW_MESSAGE,
  previewScale,
  saveEditorPanelRatio,
  visualEditPreviewUrl,
  visualEditorLabel,
  withPreviewQuery,
} from "./preview.js";

describe("shared preview helpers", () => {
  it("exposes stable device widths", () => {
    expect(PREVIEW_DEVICE_WIDTH.desktop).toBe(1280);
    expect(PREVIEW_DEVICE_WIDTH.tablet).toBe(820);
    expect(PREVIEW_DEVICE_WIDTH.mobile).toBe(390);
  });

  it("adds visual-edit and preview query params", () => {
    expect(withPreviewQuery("https://site.test/about/?a=1", "umbfyThemePreview", "abc")).toBe(
      "https://site.test/about/?a=1&umbfyThemePreview=abc",
    );
    expect(visualEditPreviewUrl("https://site.test/")).toContain("umbfyVisualEdit=1");
  });

  it("parses known preview message contracts only", () => {
    expect(parsePreviewMessage({ type: "umbfy-theme-preview", css: "body{}" })).toEqual({
      type: "umbfy-theme-preview",
      css: "body{}",
      fontsHref: null,
    });
    expect(parsePreviewMessage({ type: "umbfy-visual-select", blockKey: "k", component: "hero" })).toEqual({
      type: "umbfy-visual-select",
      blockKey: "k",
      component: "hero",
      label: null,
    });
    expect(parsePreviewMessage({ type: "umbfy-visual-ready" })).toEqual({ type: "umbfy-visual-ready" });
    expect(parsePreviewMessage({ type: "umbfy-visual-patch", headingText: "Hi" })).toEqual({
      type: "umbfy-visual-patch",
      headingText: "Hi",
      eyebrowText: undefined,
      descriptionHtml: undefined,
    });
    expect(parsePreviewMessage({ type: "evil", css: "x" })).toBeNull();
    expect(parsePreviewMessage("string")).toBeNull();
  });

  it("clamps and persists editor panel ratio", () => {
    const store: Record<string, string> = {};
    const storage = {
      getItem: (k: string) => store[k] ?? null,
      setItem: (k: string, v: string) => {
        store[k] = v;
      },
    };
    expect(clampEditorRatio(0.05)).toBe(0.22);
    expect(clampEditorRatio(0.9)).toBe(0.45);
    expect(saveEditorPanelRatio(0.33, storage)).toBe(0.33);
    expect(loadEditorPanelRatio(storage)).toBe(0.33);
  });

  it("scales preview to the stage width", () => {
    expect(previewScale(1304, "desktop")).toBe(1);
    expect(previewScale(640, "desktop")).toBeCloseTo((640 - 24) / 1280);
  });

  it("maps component aliases to labels and slugs", () => {
    expect(visualEditorLabel("umbfyHero")).toBe("Hero");
    expect(visualEditorLabel("umbfyCtaBanner")).toBe("CTA Banner");
    expect(componentSlug("umbfyFeatureGrid")).toBe("feature-grid");
  });

  it("debounces callbacks and supports cancel", () => {
    vi.useFakeTimers();
    const fn = vi.fn();
    const d = debounce(fn, 100);
    d("a");
    d("b");
    expect(fn).not.toHaveBeenCalled();
    vi.advanceTimersByTime(100);
    expect(fn).toHaveBeenCalledTimes(1);
    expect(fn).toHaveBeenCalledWith("b");
    d("c");
    d.cancel();
    vi.advanceTimersByTime(100);
    expect(fn).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("posts to preview with a scoped origin (never open * when origin is known)", () => {
    const postMessage = vi.fn();
    const frame = {
      contentWindow: { postMessage },
      getAttribute: () => "https://preview.example/page",
      src: "https://preview.example/page",
    } as unknown as HTMLIFrameElement;
    postToPreview(frame, { type: PREVIEW_MESSAGE.themeCss, css: ":root{}", fontsHref: null });
    expect(postMessage).toHaveBeenCalledWith(
      { type: "umbfy-theme-preview", css: ":root{}", fontsHref: null },
      "https://preview.example",
    );
  });
});
