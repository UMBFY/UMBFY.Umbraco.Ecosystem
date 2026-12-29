import { afterEach, describe, expect, it, vi } from "vitest";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";

vi.mock("../shared/design-palette.js", () => ({
  contrastLabel: (ratio: number) => String(ratio),
  consumeDesignPalette: (_host: unknown, set: (palette: unknown) => void) => {
    queueMicrotask(() => set({
      schemes: [{ id: "brand", name: "Brand", background: "#2563EB", foreground: "#FFFFFF", muted: "#FFFFFF", link: "#FFFFFF", border: "#FFFFFF", checks: [] }],
    }));
  },
}));

vi.mock("../shared/theme-draft.js", () => ({ observeDocumentDraft: vi.fn() }));

import "./scheme-picker.element.js";
import "./theme-color.element.js";

function config(section: boolean): UmbPropertyEditorConfigCollection {
  return {
    getValueByAlias: (alias: string) => alias === "visual" && section ? "section-surface-colours" : undefined,
  } as unknown as UmbPropertyEditorConfigCollection;
}

async function mount(section: boolean, value: string) {
  const el = document.createElement("umbfy-sk-scheme-picker");
  el.config = config(section);
  el.value = [value];
  document.body.append(el);
  await el.updateComplete;
  return el;
}

// jsdom has no SVGAElement, which the click handler of Umbraco's router checks for.
vi.stubGlobal("SVGAElement", class extends SVGElement {});

afterEach(() => document.body.replaceChildren());

describe("section surface picker", () => {
  it("uses the existing array contract, shows linked shades and supports custom colour, reset and invalid input", async () => {
    const el = await mount(true, "brand");
    const root = el.shadowRoot!;
    const changed = vi.fn();
    el.addEventListener(UmbChangeEvent.TYPE, changed);

    expect(root.querySelector('[aria-label="Shades"]')?.querySelectorAll('button.pick')).toHaveLength(11);
    root.querySelector<HTMLButtonElement>('[aria-label="Shade 200, #BED0F9"]')!.click();
    await el.updateComplete;
    expect(el.value).toEqual(["shade:brand:200"]);
    expect(changed).toHaveBeenCalled();

    const colourInput = root.querySelector<HTMLInputElement>('input[type="color"]')!;
    expect(colourInput.value).toBe("#2563eb");
    colourInput.value = "#0d9488";
    colourInput.dispatchEvent(new Event("input"));
    await el.updateComplete;
    expect(el.value).toEqual(["#0D9488"]);
    expect(root.querySelector('[aria-label="Shades"]')?.querySelectorAll('button.pick')).toHaveLength(11);

    const hex = root.querySelector<HTMLInputElement>('input[type="text"]')!;
    hex.value = "123456";
    hex.dispatchEvent(new Event("change"));
    await el.updateComplete;
    expect(el.value).toEqual(["#123456"]);
    expect(root.textContent).toContain("Custom colour is fixed");

    hex.value = "#123XYZ";
    hex.dispatchEvent(new Event("change"));
    await el.updateComplete;
    expect(el.value).toEqual(["#123456"]);
    expect(root.querySelector('[role="alert"]')).toBeTruthy();

    root.querySelector<HTMLButtonElement>('button.clear')!.click();
    await el.updateComplete;
    expect(el.value).toBeUndefined();
  });

  it("shares Heading colour's compact native swatch, HEX and Clear controls", async () => {
    const heading = document.createElement("umbfy-sk-theme-color");
    heading.value = "#0d9488";
    document.body.append(heading);
    await heading.updateComplete;
    const section = await mount(true, "#0D9488");
    for (const editor of [heading, section]) {
      const row = editor.shadowRoot!.querySelector(".row")!;
      expect(row.querySelector<HTMLInputElement>('input[type="color"]')?.value).toBe("#0d9488");
      expect(row.querySelector<HTMLInputElement>("input.hex")?.value.toLowerCase()).toBe("#0d9488");
      expect(row.querySelector("button.clear")?.textContent).toContain("Clear");
    }
    heading.shadowRoot!.querySelector<HTMLButtonElement>("button.clear")!.click();
    await heading.updateComplete;
    expect(heading.value).toBeUndefined();
    expect(section.value).toEqual(["#0D9488"]);
  });

  it("does not enable custom surfaces on other scheme data types and keeps their stored scheme", async () => {
    const el = await mount(false, "brand");
    expect(el.shadowRoot?.querySelector(".section-colours")).toBeNull();
    expect(el.value).toEqual(["brand"]);
  });
});
