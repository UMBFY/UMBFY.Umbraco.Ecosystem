import { describe, expect, it } from "vitest";
import {
  applyPreset,
  BREAKPOINT_PRESETS,
  CORNER_PREVIEW,
  DEFAULT_RECIPE,
  extractPalette,
  essentialsChecklist,
  FONT_PAIRINGS,
  hasOverrides,
  isLocked,
  MOTION_INTENSITIES,
  motionIntensity,
  motionPreview,
  sectionSummary,
  normalizeHex,
  previewUrl,
  resetSection,
  setBreakpoints,
  setLogo,
  setMotion,
  setOptional,
  setSpacing,
  SHADOW_PREVIEW,
  toRecipe,
  LOGO_SIZES,
} from "./theme-designer.js";

describe("theme designer helpers", () => {
  it("merges stored values over the defaults, section by section", () => {
    expect(toRecipe(null)).toEqual(DEFAULT_RECIPE);
    expect(toRecipe("not json")).toEqual(DEFAULT_RECIPE);
    const recipe = toRecipe(JSON.stringify({ colors: { primary: "#FF0000" }, type: { baseSize: 18 } }));
    expect(recipe.colors).toEqual({ primary: "#FF0000", background: "white" });
    expect(recipe.type.baseSize).toBe(18);
    expect(recipe.type.scale).toBe("balanced");
    expect(recipe.fonts.heading.id).toBe("system:sans");
  });

  it("applies a preset but keeps the locks and drops overrides", () => {
    const current = toRecipe({ locks: ["colors"], overrides: { "color.status.error": "#B91C1C" } });
    const next = applyPreset(current, toRecipe({ colors: { primary: "#111111" } }), "umbfy.preset.bold");
    expect(next.colors.primary).toBe("#111111");
    expect(next.basedOn).toBe("umbfy.preset.bold");
    expect(next.locks).toEqual(["colors"]);
    expect(next.overrides).toBeNull();
  });

  it("only locks panels for people who cannot manage locks", () => {
    const recipe = toRecipe({ locks: ["fonts"] });
    expect(isLocked(recipe, "fonts", false)).toBe(true);
    expect(isLocked(recipe, "fonts", true)).toBe(false);
    expect(isLocked(recipe, "colors", false)).toBe(false);
  });

  it("normalises hex colours", () => {
    expect(normalizeHex("#abc")).toBe("#AABBCC");
    expect(normalizeHex("12ab34")).toBe("#12AB34");
    expect(normalizeHex("#12ab34ff")).toBe("#12AB34");
    expect(normalizeHex("red")).toBeNull();
    expect(normalizeHex("")).toBeNull();
  });

  it("adds or replaces the preview token on the backoffice origin", () => {
    const origin = window.location.origin;
    expect(previewUrl("https://site.test/about/?a=1", "umbfyThemePreview", "abc")).toBe(
      `${origin}/about/?a=1&umbfyThemePreview=abc`,
    );
    expect(previewUrl("https://foreign.test/?umbfyThemePreview=old", "umbfyThemePreview", "new")).toBe(
      `${origin}/?umbfyThemePreview=new`,
    );
    expect(previewUrl("/home/", "umbfyThemePreview", "tok")).toBe(
      `${origin}/home/?umbfyThemePreview=tok`,
    );
  });

  it("picks brand colours from a logo and ignores white, black, grey and transparent pixels", () => {
    const px = (r: number, g: number, b: number, a = 255, n = 1) => Array.from({ length: n }, () => [r, g, b, a]).flat();
    const data = [
      ...px(255, 255, 255, 255, 50),
      ...px(0, 0, 0, 255, 50),
      ...px(128, 128, 128, 255, 50),
      ...px(10, 200, 10, 0, 50),
      ...px(37, 99, 235, 255, 20),
      ...px(234, 88, 12, 255, 10),
    ];
    expect(extractPalette(data)).toEqual(["#2563EB", "#EA580C"]);
  });

  it("ships unique font pairings", () => {
    expect(new Set(FONT_PAIRINGS.map((p) => p.name)).size).toBe(FONT_PAIRINGS.length);
  });

  it("tracks Essentials first-run checklist from the recipe", () => {
    const empty = essentialsChecklist(toRecipe(null));
    expect(empty.every((item) => !item.done)).toBe(true);
    const started = essentialsChecklist(applyPreset(toRecipe(null), toRecipe({ colors: { primary: "#111111" } }), "umbfy.preset.bold"));
    expect(started.every((item) => item.done)).toBe(true);
    const colourOnly = essentialsChecklist(toRecipe({ colors: { primary: "#FF0000" } }));
    expect(colourOnly.find((i) => i.id === "colour")?.done).toBe(true);
    expect(colourOnly.find((i) => i.id === "preset")?.done).toBe(false);
  });
});

describe("theme designer 2.0 editing (schema 2)", () => {
  it("sets and resets inheritable choices without touching the original ones", () => {
    const base = toRecipe({ shape: { corners: "rounded" } });
    const leaf = setOptional(base, "shape", "cards", "leaf");
    expect(leaf.shape).toEqual({ ...base.shape, cards: "leaf" });
    expect(base.shape.cards).toBeUndefined(); // immutable

    const reset = setOptional(leaf, "shape", "cards", null);
    expect("cards" in reset.shape).toBe(false);
    expect(reset.shape.corners).toBe("rounded");
    expect(JSON.parse(JSON.stringify(reset))).toEqual(JSON.parse(JSON.stringify(base)));
  });

  it("removes empty spacing and motion sections so the theme inherits everything", () => {
    let r = setSpacing(toRecipe(null), "section", "spacious");
    expect(r.spacing).toEqual({ section: "spacious" });
    r = setSpacing(r, "gutter", "roomy");
    expect(r.spacing).toEqual({ section: "spacious", gutter: "roomy" });
    r = setSpacing(setSpacing(r, "section", null), "gutter", null);
    expect(r.spacing).toBeNull();

    expect(setMotion(toRecipe(null), "speed", null).motion).toBeNull();
  });

  it("sets and clears breakpoint presets without changing other recipe fields", () => {
    expect(BREAKPOINT_PRESETS.map((p) => p.id)).toEqual(["compact", "standard", "wide"]);
    const withBp = setBreakpoints(toRecipe(null), "compact");
    expect(withBp.breakpoints).toEqual({ preset: "compact" });
    expect(hasOverrides(withBp, "breakpoints")).toBe(true);
    expect(setBreakpoints(withBp, null).breakpoints).toBeNull();
    expect(hasOverrides(resetSection(withBp, "breakpoints"), "breakpoints")).toBe(false);
  });

  it("sets logo size, custom height and show-name, and clears an empty logo section", () => {
    expect(LOGO_SIZES.map((s) => s.id)).toEqual(["small", "medium", "large", "xlarge"]);
    let r = setLogo(toRecipe(null), { size: "large" });
    expect(r.logo).toEqual({ size: "large" });
    r = setLogo(r, { showName: true });
    expect(r.logo).toEqual({ size: "large", showName: true });
    r = setLogo(r, { height: 48 });
    expect(r.logo).toEqual({ height: 48, showName: true });
    expect("size" in (r.logo ?? {})).toBe(false);
    r = setLogo(r, { showName: false, height: null });
    expect(r.logo).toBeNull();
  });

  it("applies and recognises motion intensities", () => {
    const lively = MOTION_INTENSITIES.find((p) => p.id === "lively")!;
    const r = toRecipe({ motion: lively.motion });
    expect(motionIntensity(r)).toBe("lively");
    expect(motionIntensity(setMotion(r, "easing", "gentle"))).toBeNull(); // customised
    expect(motionIntensity(toRecipe(null))).toBeNull();
    expect(motionPreview(r)).toEqual({ duration: "180ms", easing: "cubic-bezier(0.2, 0.8, 0.2, 1)", lift: "-4px" });
    expect(motionPreview(toRecipe(null))).toEqual({ duration: "250ms", easing: "ease", lift: "-2px" });
  });

  it("resets a whole section to its inherited values and reports when there is something to reset", () => {
    const r = toRecipe({
      type: { baseSize: 18, bodyWeight: "light", headingTracking: "tight" },
      shape: { corners: "pill", inputs: "pill", cardShadow: "floating" },
      layout: { width: "wide", sectionWidth: "full", headingAlign: "center" },
      spacing: { section: "extra" },
      motion: { speed: "slow" },
    });
    for (const section of ["type", "shape", "layout", "spacing", "motion"] as const) {
      expect(hasOverrides(r, section)).toBe(true);
      expect(hasOverrides(resetSection(r, section), section)).toBe(false);
    }

    const type = resetSection(r, "type").type;
    expect(type.baseSize).toBe(18);
    expect(type.bodyWeight).toBeUndefined();
    expect(resetSection(r, "shape").shape.corners).toBe("pill");
    expect(resetSection(r, "layout").layout).toEqual({ width: "wide", density: "balanced" });
    expect(resetSection({ ...r, logo: { size: "large" } }, "layout").logo).toBeNull();
    expect(hasOverrides(toRecipe({ logo: { size: "small" } }), "layout")).toBe(true);
    expect(hasOverrides(toRecipe(null), "spacing")).toBe(false);
  });

  it("starts new themes on schema 2 and keeps schema 1 values as they are", () => {
    expect(DEFAULT_RECIPE.schemaVersion).toBe(2);
    const old = toRecipe({ schemaVersion: 1, shape: { corners: "soft", buttons: "pill", buttonCase: "normal", shadows: "none" } });
    expect(old.spacing).toBeUndefined();
    expect(old.motion).toBeUndefined();
    expect(old.shape.cards).toBeUndefined();
  });

  it("has a tile preview for every corner and shadow choice", () => {
    for (const c of ["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"]) expect(CORNER_PREVIEW[c]).toBeDefined();
    for (const s of ["none", "subtle", "soft", "elevated", "floating", "strong"]) expect(SHADOW_PREVIEW[s]).toBeDefined();
  });
});

describe("sectionSummary", () => {
  const recipe = toRecipe({ colors: { primary: "#c2410c", background: "warm" }, fonts: { heading: { id: "google:fraunces" }, body: { id: "google:dm-sans" } } });

  it("summarises each section in words", () => {
    expect(sectionSummary(recipe, "colors")).toBe("#C2410C");
    expect(sectionSummary(recipe, "backgrounds")).toBe("Warm page");
    expect(sectionSummary(recipe, "breakpoints")).toBe("Default (40 / 64 / 80 rem)");
    expect(sectionSummary({ ...recipe, breakpoints: { preset: "wide" } }, "breakpoints")).toBe("Wide · 48rem / 72rem / 90rem");
    expect(sectionSummary(recipe, "fonts", (id) => ({ "google:fraunces": "Fraunces", "google:dm-sans": "DM Sans" })[id] ?? id)).toBe("Fraunces / DM Sans");
    expect(sectionSummary(recipe, "type")).toBe("16px · Balanced headings");
    expect(sectionSummary(recipe, "shape")).toBe("Soft corners · Rounded buttons · Subtle shadows");
    expect(sectionSummary(recipe, "layout")).toBe("Standard width");
    expect(sectionSummary({ ...recipe, logo: { size: "large", showName: true } }, "layout")).toBe("Standard width · Large logo · name with logo");
    expect(sectionSummary(recipe, "start", undefined, "Studio")).toBe("Based on Studio");
    expect(sectionSummary(recipe, "locks")).toBe("Nothing locked");
  });

  it("names a motion intensity, or Custom for hand-picked values", () => {
    expect(sectionSummary(recipe, "motion")).toBe("Default");
    expect(sectionSummary({ ...recipe, motion: { speed: "fast", easing: "snappy", hoverLift: "strong" } }, "motion")).toBe("Lively");
    expect(sectionSummary({ ...recipe, motion: { speed: "slow" } }, "motion")).toBe("Custom");
  });

  it("shows one font once and counts tokens", () => {
    expect(sectionSummary(toRecipe(null), "fonts", () => "System")).toBe("System");
    expect(sectionSummary({ ...recipe, overrides: { a: "1", b: "2" } }, "advanced")).toBe("2 tokens");
  });
});
