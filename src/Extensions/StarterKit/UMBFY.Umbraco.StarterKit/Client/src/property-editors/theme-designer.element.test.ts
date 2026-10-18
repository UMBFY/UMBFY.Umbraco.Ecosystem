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
    for (const label of ["Colour schemes", "Button Styles", "Content Styles"]) {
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
      "02. Colors",
      "03. Typography",
      "04. Content Styles",
      "05. Button Styles",
      "06. Header Styles",
      "07. Footer Styles",
      "08. Shape & Motion",
      "09. Layout & Responsive",
      "10. Advanced",
    ]);
    await open("Page feel");
    expect(editor.shadowRoot!.querySelector("h2")?.textContent).toBe("Page feel");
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
    await open("Button Styles");
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Default button appearance"]')?.disabled).toBe(true);
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Reusable button styles"]')?.disabled).toBe(false);
  });

  it("preserves the colour lock on moved libraries", async () => {
    editor.value = { ...toRecipe(null), locks: ["colors"] };
    await allSettings();
    await open("Button Styles");
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Default button appearance"]')?.disabled).toBe(false);
    expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>('[aria-label="Reusable button styles"]')?.disabled).toBe(true);
    for (const label of ["Colour schemes", "Content Styles"]) {
      await open(label);
      expect(editor.shadowRoot!.querySelector<HTMLFieldSetElement>("fieldset")?.disabled).toBe(true);
    }
  });

  it("adds a reusable button style using the existing recipe format", async () => {
    await allSettings();
    await open("Button Styles");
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
