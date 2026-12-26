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

import "./scheme-picker.element.js";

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

afterEach(() => document.body.replaceChildren());

describe("section surface picker", () => {
  it("uses the existing array contract, shows linked shades and supports custom colour, reset and invalid input", async () => {
    const el = await mount(true, "brand");
    const root = el.shadowRoot!;
    const changed = vi.fn();
    el.addEventListener(UmbChangeEvent.TYPE, changed);

    expect(root.querySelector('[aria-label="Shades"]')?.querySelectorAll('[role="radio"]')).toHaveLength(11);
    root.querySelector<HTMLButtonElement>('[aria-label="Shade 200, #BED0F9"]')!.click();
    await el.updateComplete;
    expect(el.value).toEqual(["shade:brand:200"]);
    expect(changed).toHaveBeenCalled();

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

    root.querySelector<HTMLButtonElement>('[aria-label="Inherit: Follows the theme or base"]')!.click();
    await el.updateComplete;
    expect(el.value).toBeUndefined();
  });

  it("does not enable custom surfaces on other scheme data types and keeps their stored scheme", async () => {
    const el = await mount(false, "brand");
    expect(el.shadowRoot?.querySelector(".section-colours")).toBeNull();
    expect(el.value).toEqual(["brand"]);
  });
});
