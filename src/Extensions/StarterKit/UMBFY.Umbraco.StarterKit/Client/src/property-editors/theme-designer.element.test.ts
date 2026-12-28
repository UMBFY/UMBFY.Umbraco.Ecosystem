import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbfySkThemeDesignerElement } from "./theme-designer.element.js";
import { toRecipe } from "../shared/theme-designer.js";

let editor: UmbfySkThemeDesignerElement;

beforeEach(async () => {
  localStorage.clear();
  // Umbraco's global anchor handler checks this browser interface, absent in jsdom.
  vi.stubGlobal("SVGAElement", class extends SVGElement {});
  vi.stubGlobal("ResizeObserver", class {
    observe() {}
    disconnect() {}
  });
  editor = new UmbfySkThemeDesignerElement();
  document.body.append(editor);
  await editor.updateComplete;
});

afterEach(() => {
  editor.remove();
  vi.unstubAllGlobals();
});

async function open(label: string) {
  const button = [...editor.shadowRoot!.querySelectorAll<HTMLButtonElement>(".td-nav-item")]
    .find((item) => item.querySelector("span")?.textContent?.startsWith(label));
  expect(button, label).toBeDefined();
  button!.click();
  await editor.updateComplete;
}

async function allSettings() {
  const modeButtons = [...editor.shadowRoot!.querySelectorAll<HTMLButtonElement>(".td-mode button")];
  modeButtons[1].click();
  await editor.updateComplete;
}

describe("Theme Designer settings navigation", () => {
  it("keeps Essentials focused on brand, fonts and space", async () => {
    const groups = [...editor.shadowRoot!.querySelectorAll(".td-nav-group h3")].map((h) => h.textContent?.trim());
    expect(groups).toEqual([
      "Start here",
      "Brand",
      "Fonts",
      "Size & space",
      "Corners & buttons",
    ]);
    expect(editor.shadowRoot!.querySelector(".td-checklist")).toBeTruthy();
    await open("Fonts");
    expect(editor.shadowRoot!.querySelectorAll(".td-pairing").length).toBeGreaterThan(3);
    expect(editor.shadowRoot!.textContent).toContain("Heading looks like this");
  });

  it("exposes style libraries only in All settings", async () => {
    expect([...editor.shadowRoot!.querySelectorAll(".td-nav-item")]
      .some((item) => item.textContent?.includes("Colour schemes"))).toBe(false);
    await allSettings();
    const recipe = structuredClone(editor.value);
    const changed = vi.fn();
    editor.addEventListener("change", changed);
    for (const label of ["Colour schemes", "Button styles", "Text styles"]) {
      await open(label);
      expect(editor.shadowRoot!.querySelector("h2")?.textContent).toBe(label);
    }
    expect(editor.value).toEqual(recipe);
    expect(changed).not.toHaveBeenCalled();
  });

  it("finds sections by familiar terms in All settings", async () => {
    await allSettings();
    const search = editor.shadowRoot!.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = "padding";
    search.dispatchEvent(new Event("input", { bubbles: true }));
    await editor.updateComplete;
    const paddingMatches = [...editor.shadowRoot!.querySelectorAll(".td-nav-item")];
    expect(paddingMatches.length).toBeGreaterThanOrEqual(1);
    expect(paddingMatches.some((item) => item.textContent?.includes("Space"))).toBe(true);
    search.value = "zzzzzz";
    search.dispatchEvent(new Event("input", { bubbles: true }));
    await editor.updateComplete;
    expect(editor.shadowRoot!.querySelector('[role="status"]')?.textContent).toContain("No matching sections");
  });

  it("exposes Theme Engine R02 navigation groups in All settings", async () => {
    await allSettings();
    const allSettingsGroups = [...editor.shadowRoot!.querySelectorAll(".td-nav-group h3")].map((h) => h.textContent?.trim());
    expect(allSettingsGroups).toEqual([
      "01. General",
      "02. Colours",
      "03. Typography",
      "04. Text styles",
      "05. Button styles",
      "06. Header",
      "07. Footer",
      "08. Shape & motion",
      "09. Layout & responsive",
      "10. Advanced",
    ]);
    await open("Page & surfaces");
    expect(editor.shadowRoot!.querySelector("h2")?.textContent).toBe("Page & surfaces");
    expect(editor.shadowRoot!.textContent).toContain("Page background");
    await open("Breakpoints");
    expect(editor.shadowRoot!.querySelector("h2")?.textContent).toBe("Breakpoints");
    const changed = vi.fn();
    editor.addEventListener("change", changed);
    const compact = [...editor.shadowRoot!.querySelectorAll<HTMLButtonElement>(".td-preset")]
      .find((button) => button.textContent?.includes("Compact"));
    compact!.click();
    await editor.updateComplete;
    expect(editor.value.breakpoints?.preset).toBe("compact");
    expect(changed).toHaveBeenCalledOnce();
  });

  it("keeps button appearance locked independently from reusable styles", async () => {
    editor.value = { ...toRecipe(null), locks: ["shape"] };
    await allSettings();
    await open("Button styles");
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Reusable button styles"]')?.disabled).toBe(false);
    await open("Corners & buttons");
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>("fieldset")?.disabled).toBe(true);
  });

  it("preserves the colour lock on moved libraries", async () => {
    editor.value = { ...toRecipe(null), locks: ["colors"] };
    await allSettings();
    await open("Button styles");
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Reusable button styles"]')?.disabled).toBe(true);
    for (const label of ["Colour schemes", "Text styles", "Header colours", "Footer colours"]) {
      await open(label);
      expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>("fieldset")?.disabled).toBe(true);
    }
  });

  it("adds a reusable button style using the existing recipe format", async () => {
    await allSettings();
    await open("Button styles");
    const changed = vi.fn();
    editor.addEventListener("change", changed);
    const add = [...editor.shadowRoot!.querySelectorAll<HTMLButtonElement>("button")]
      .find((button) => button.textContent?.includes("+ Add a button style"));
    add!.click();
    await editor.updateComplete;
    const custom = editor.value.buttons?.styles?.find((s) => /^umbfy-btn-\d+$/.test(s.id));
    expect(custom).toMatchObject({ name: "Button 1", base: "solid", scheme: "brand" });
    expect(editor.value.buttons?.nextId).toBeGreaterThan(1);
    expect(changed).toHaveBeenCalledOnce();
  });

  it("shows developer settings in All settings and returns safely to Essentials", async () => {
    await allSettings();
    await open("CSS & developer");
    expect(editor.shadowRoot!.textContent).toContain("Individual design tokens");
    const modeButtons = [...editor.shadowRoot!.querySelectorAll<HTMLButtonElement>(".td-mode button")];
    modeButtons[0].click();
    await editor.updateComplete;
    expect(editor.shadowRoot!.querySelector("h2")?.textContent).toBe("Starting look");
    expect([...editor.shadowRoot!.querySelectorAll(".td-nav-item")].some((item) => item.textContent?.includes("CSS & developer"))).toBe(false);
  });
});

// ------------------------------------------------------------------ 0.71 visual controls

const SCHEMES = [
  { id: "page", name: "Page", builtIn: true, background: "#FFFFFF", foreground: "#0F172A", muted: "#475569", link: "#2563EB", border: "#E2E8F0", hover: "#F1F5F9", checks: [{ pair: "text", ratio: 17.1, required: 4.5, passes: true, blocking: true }] },
  { id: "surface", name: "Surface", builtIn: true, background: "#FFFFFF", foreground: "#0F172A", muted: "#475569", link: "#2563EB", border: "#E2E8F0", hover: "#F1F5F9", checks: [] },
  { id: "brand", name: "Brand", builtIn: true, background: "#2563EB", foreground: "#FFFFFF", muted: "#DBEAFE", link: "#FFFFFF", border: "#93C5FD", hover: "#1D4ED8", checks: [] },
  { id: "dark", name: "Dark", builtIn: true, background: "#0F172A", foreground: "#F8FAFC", muted: "#CBD5E1", link: "#F8FAFC", border: "#334155", hover: "#1E293B", checks: [] },
];

function withPreview() {
  (editor as unknown as { _preview: unknown })._preview = {
    token: "t", queryKey: "q", css: "", contrast: [], schemes: SCHEMES,
    colors: [{ id: "color.primary", name: "Main colour", value: "#2563EB" }, { id: "color.text.inverse", name: "Light text", value: "#F8FAFC" }],
    auto: { accent: "#F59E0B" },
  };
}

const root = () => editor.shadowRoot!;
const radioIn = (group: string, label: string) =>
  [...root().querySelectorAll<HTMLElement>(`[role="radiogroup"][aria-label="${group}"] [role="radio"]`)]
    .find((r) => (r.getAttribute("aria-label") ?? r.textContent ?? "").includes(label));

describe("Theme Designer visual controls (0.71)", () => {
  it("edits the header by part: dropdown background from a swatch, stored as before", async () => {
    withPreview();
    await allSettings();
    await open("Header colours");
    expect(root().querySelector(".cm-header")).toBeTruthy();
    radioIn("Part to change", "Dropdown")!.click();
    await editor.updateComplete;
    radioIn("Dropdown background", "Dark")!.click();
    await editor.updateComplete;
    expect(editor.value.header?.dropdownBackground).toBe("dark");
    radioIn("Dropdown background", "Default")!.click();
    await editor.updateComplete;
    expect(editor.value.header).toBeNull();
  });

  it("offers theme colours for link text and keeps an older scheme value visible", async () => {
    withPreview();
    editor.value = { ...toRecipe(null), header: { navText: "brand" } };
    await allSettings();
    await open("Header colours");
    radioIn("Part to change", "Links")!.click();
    await editor.updateComplete;
    expect(radioIn("Link colour", "Text of Brand")?.getAttribute("aria-checked")).toBe("true");
    radioIn("Link colour", "Light text")!.click();
    await editor.updateComplete;
    expect(editor.value.header?.navText).toBe("color.text.inverse");
  });

  it("moves and selects with the arrow keys (one tab stop per group)", async () => {
    await allSettings();
    await open("Corners & buttons");
    const radios = [...root().querySelectorAll<HTMLElement>('[role="radiogroup"][aria-label="Corners"] [role="radio"]')];
    expect(radios.filter((r) => r.tabIndex === 0)).toHaveLength(1);
    const checked = radios.findIndex((r) => r.getAttribute("aria-checked") === "true");
    radios[checked].dispatchEvent(new KeyboardEvent("keydown", { key: "ArrowRight", bubbles: true }));
    await editor.updateComplete;
    expect(editor.value.shape.corners).toBe(["sharp", "subtle", "soft", "rounded", "extra", "pill"][(checked + 1) % 6]);
  });

  it("builds a gradient text style with an angle", async () => {
    withPreview();
    await allSettings();
    await open("Text styles");
    radioIn("Background", "Gradient")!.click();
    await editor.updateComplete;
    const style = editor.value.text!.styles[0];
    expect(style).toMatchObject({ scheme: null, gradientFrom: "brand", gradientTo: "dark", gradientAngle: 135 });
    // The angle is a dial, not a slider: a detent sets it, and the arrow keys move it by a step.
    const dial = root().querySelector<HTMLElement>('[role="slider"][aria-label="Angle"]')!;
    expect(dial.getAttribute("aria-valuenow")).toBe("135");
    const detent = [...root().querySelectorAll<HTMLButtonElement>(".vc-dial-detent")]
      .find((b) => b.textContent?.trim() === "90°")!;
    detent.click();
    await editor.updateComplete;
    expect(editor.value.text!.styles[0].gradientAngle).toBe(90);

    dial.dispatchEvent(new KeyboardEvent("keydown", { key: "ArrowRight", bubbles: true }));
    await editor.updateComplete;
    expect(editor.value.text!.styles[0].gradientAngle).toBe(95);
  });

  it("gives a button style its own hover colours and movement", async () => {
    withPreview();
    await allSettings();
    await open("Button styles");
    const hover = root().querySelector<HTMLDetailsElement>("details.td-sub")!;
    hover.open = true;
    await editor.updateComplete;
    radioIn("Movement", "Lift")!.click();
    await editor.updateComplete;
    expect(editor.value.buttons!.styles[0]).toMatchObject({ hoverEffect: "lift" });
  });

  it("sets a button style's kind and shape from tiles", async () => {
    withPreview();
    await allSettings();
    await open("Button styles");
    radioIn("Kind", "Outline")!.click();
    await editor.updateComplete;
    radioIn("Shape", "Pill")!.click();
    await editor.updateComplete;
    expect(editor.value.buttons!.styles[0]).toMatchObject({ base: "outline", shape: "pill" });
    radioIn("Shape", "Default")!.click();
    await editor.updateComplete;
    expect(editor.value.buttons!.styles[0].shape).toBeNull();
  });

  it("shows what Auto gives instead of a made-up grey", async () => {
    withPreview();
    await open("Brand colours");
    const auto = [...root().querySelectorAll<HTMLButtonElement>(".td-auto")].find((b) => b.title.includes("#F59E0B"));
    expect(auto?.getAttribute("aria-pressed")).toBe("true");
    expect(root().querySelector<HTMLInputElement>('input[type="color"][aria-label="Accent"]')!.value.toUpperCase()).toBe("#F59E0B");
  });

  it("picks a font from a searchable specimen list", async () => {
    (editor as unknown as { _options: unknown })._options = {
      presets: [], lockablePanels: [], canManageLocks: false, sites: [],
      fonts: [
        { id: "system:sans", name: "System Sans", source: "system", category: "sans", stack: "system-ui" },
        { id: "google:lora", name: "Lora", source: "google", category: "serif", stack: "Lora, serif" },
      ],
    };
    await open("Fonts");
    const search = root().querySelector<HTMLInputElement>('input[aria-label="Search headings"]')!;
    search.value = "lor";
    search.dispatchEvent(new Event("input"));
    await editor.updateComplete;
    const lora = radioIn("Headings", "Lora")!;
    lora.click();
    await editor.updateComplete;
    expect(editor.value.fonts.heading.id).toBe("google:lora");
    expect(document.head.querySelector<HTMLLinkElement>("link[data-umbfy-specimens]")?.href).toContain("family=Lora");
  });
});

