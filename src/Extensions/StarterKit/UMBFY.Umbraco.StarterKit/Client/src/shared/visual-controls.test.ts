import { describe, expect, it, vi } from "vitest";
import { render } from "@umbraco-cms/backoffice/external/lit";
import { optionGrid, stopSlider, swatchPicker } from "./visual-controls.js";
import { footerColours, headerColours, type ChromePalette } from "./chrome-preview.js";

function mount(template: unknown): HTMLElement {
  const host = document.createElement("div");
  document.body.append(host);
  render(template, host);
  return host;
}

const radios = (host: HTMLElement) => [...host.querySelectorAll<HTMLElement>('[role="radio"]')];

describe("optionGrid", () => {
  it("is a radio group with one tab stop and an inherit tile that clears the value", () => {
    const onChange = vi.fn();
    const host = mount(optionGrid({
      label: "Shape", value: "pill", inherit: { detail: "Rounded" }, onChange,
      options: [{ value: "square", label: "Square" }, { value: "pill", label: "Pill" }],
    }));
    expect(host.querySelector('[role="radiogroup"]')?.getAttribute("aria-label")).toBe("Shape");
    expect(radios(host).map((r) => r.tabIndex)).toEqual([-1, -1, 0]);
    radios(host)[0].click();
    expect(onChange).toHaveBeenCalledWith(null);
  });

  it("keeps a value it does not know visible instead of dropping it", () => {
    const host = mount(optionGrid({ label: "Kind", value: "neon", onChange: () => undefined, options: [{ value: "solid", label: "Filled" }] }));
    expect(host.textContent).toContain("Current: neon");
  });
});

describe("swatchPicker", () => {
  it("shows a custom hex as the custom swatch and an unknown value by its description", () => {
    const groups = [{ kind: "scheme" as const, swatches: [{ value: "dark", label: "Dark", background: "#0F172A", foreground: "#FFF" }] }];
    const custom = mount(swatchPicker({ label: "Bar", value: "#ff0000", groups, onChange: () => undefined, custom: true }));
    expect(custom.querySelector(".vc-swatch--custom")?.getAttribute("aria-checked")).toBe("true");
    const unknown = mount(swatchPicker({ label: "Bar", value: "brand", groups, onChange: () => undefined, describeUnknown: (v) => `Text of ${v}` }));
    expect(unknown.textContent).toContain("Text of brand");
  });
});

describe("stopSlider", () => {
  it("sets a value from a labelled stop", () => {
    const onInput = vi.fn();
    const host = mount(stopSlider({ label: "Text size", value: 16, min: 15, max: 20, stops: [{ value: 18, label: "18" }], format: (v) => `${v}px`, onInput }));
    host.querySelector<HTMLButtonElement>(".vc-stop")!.click();
    expect(onInput).toHaveBeenCalledWith(18);
    expect(host.querySelector("output")?.textContent).toBe("16px");
  });
});

describe("chrome colours (what the mock-up shows = what the site gets)", () => {
  const palette: ChromePalette = {
    schemes: [
      { id: "page", name: "Page", builtIn: true, background: "#FFFFFF", foreground: "#0F172A", muted: "", link: "", border: "", hover: "", checks: [] },
      { id: "dark", name: "Dark", builtIn: true, background: "#0F172A", foreground: "#F8FAFC", muted: "", link: "", border: "", hover: "", checks: [] },
    ],
    colors: [{ id: "color.primary", name: "Main colour", value: "#2563EB" }, { id: "color.text.primary", name: "Text", value: "#0F172A" }],
  };

  it("a scheme on a surface brings its text colour; a chosen text colour wins", () => {
    const h = headerColours({ background: "dark", dropdownBackground: "dark", dropdownText: "#FFCC00" }, palette);
    expect(h).toMatchObject({ bar: "#0F172A", barText: "#F8FAFC", link: "#F8FAFC", dropdown: "#0F172A", dropdownText: "#FFCC00", hover: "#2563EB" });
  });

  it("the footer defaults to the dark scheme and 'Same as page' uses the page colours", () => {
    expect(footerColours(null, palette)).toMatchObject({ footer: "#0F172A", text: "#F8FAFC" });
    expect(footerColours({ background: "inherit" }, palette)).toMatchObject({ footer: "#FFFFFF", text: "#0F172A" });
  });
});
