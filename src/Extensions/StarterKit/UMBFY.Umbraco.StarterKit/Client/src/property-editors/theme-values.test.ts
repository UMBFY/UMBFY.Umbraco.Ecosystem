import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbfySkThemePresetPickerElement } from "./theme-preset-picker.element.js";
import { UmbfySkColourPalettePickerElement } from "./colour-palette-picker.element.js";
import { UmbfySkThemeColorElement } from "./theme-color.element.js";
import { UmbfySkPaletteModalElement } from "../modals/palette-modal.element.js";
import { UmbfySkReplaceValuesModalElement } from "../modals/replace-values-modal.element.js";
import { UMBFY_REPLACE_VALUES_MODAL } from "../modals/replace-values-modal.token.js";
import { THEME_COLOUR_FIELDS } from "../shared/theme-swatches.js";
import type { ThemeDesignerPreset } from "../api/theme-designer.api.js";

const openModal = vi.hoisted(() => vi.fn());
vi.mock("@umbraco-cms/backoffice/modal", async (original) => ({
  ...(await original<typeof import("@umbraco-cms/backoffice/modal")>()),
  umbOpenModal: openModal,
}));

// jsdom has no form validation on element internals, which Umbraco's buttons use.
Object.assign(ElementInternals.prototype, { setValidity: () => {}, setFormValue: () => {}, checkValidity: () => true });

const presets = [
  { id: "saas", name: "SaaS", values: { colorPrimary: "#111111", colorText: "#222222", spacingSection: ["spacious"], typeBaseSize: "16" } },
  { id: "studio", name: "Studio", values: { colorPrimary: "#333333", colorText: null, spacingSection: null, spacingGap: null, typeBaseSize: "17" } },
].map((p) => ({ description: "", recipe: {}, ...p })) as unknown as ThemeDesignerPreset[];

const palettes = [
  { id: "ocean", name: "Ocean", mood: "", values: { colorPrimary: "#0369A1", colorText: "#0F172A", colorHeading: "#0B1324" } },
  { id: "rose", name: "Rose", mood: "", values: { colorPrimary: "#BE123C", colorText: "#2A1219", colorHeading: "#1C0A10" } },
];

class HostElement extends UmbLitElement {}
customElements.define("umbfy-test-theme-host", HostElement);

let host: HostElement;
let theme: UmbObjectState<Record<string, unknown>>;
let sidebar: ReturnType<typeof vi.fn>;

const settle = async () => new Promise((resolve) => setTimeout(resolve, 20));

function start(values: Record<string, unknown>): void {
  theme = new UmbObjectState<Record<string, unknown>>({ ...values });
}

beforeEach(() => {
  vi.stubGlobal("SVGAElement", class extends SVGElement {});
  openModal.mockReset();
  sidebar = vi.fn();
  host = new HostElement();
  host.attachShadow({ mode: "open" });
  host.provideContext(UMB_PROPERTY_DATASET_CONTEXT, {
    getHostElement: () => host,
    getProperties: async () => Object.entries(theme.getValue()).map(([alias, value]) => ({ alias, value })),
    propertyValueByAlias: async (alias: string) => theme.asObservablePart((t) => t[alias]),
    setPropertyValue: (alias: string, value: unknown) => theme.setValue({ ...theme.getValue(), [alias]: value }),
  } as never);
  host.provideContext(UMB_CONTENT_WORKSPACE_CONTEXT, {
    getHostElement: () => host,
    IS_CONTENT_WORKSPACE_CONTEXT: true,
    propertyValueByAlias: async (alias: string) => theme.asObservablePart((t) => t[alias]),
    structure: { getPropertyStructureByAlias: async (alias: string) => (alias === "spacingSection" ? { name: "Section padding" } : undefined) },
  } as never);
  host.provideContext(UMB_MODAL_MANAGER_CONTEXT, { getHostElement: () => host, open: () => ({ onSubmit: sidebar }) } as never);
  document.body.append(host);
});

afterEach(() => {
  host.remove();
  vi.unstubAllGlobals();
});

async function mount<T extends UmbLitElement>(element: T, state: Record<string, unknown>): Promise<T> {
  Object.assign(element, state);
  host.shadowRoot!.append(element);
  await settle();
  await element.updateComplete;
  return element;
}

const asked = () => openModal.mock.calls[0]?.[2].data;
const press = async (element: UmbLitElement, selector: string) => {
  const target = element.shadowRoot!.querySelector<HTMLElement>(selector);
  expect(target, selector).toBeTruthy();
  target!.dispatchEvent(new MouseEvent("click"));
  await settle();
  await element.updateComplete;
};

describe("picking another design", () => {
  const untouched = { colorPrimary: "#111111", colorText: "#222222", spacingSection: ["spacious"], spacingGap: [], typeBaseSize: 16, customCss: ".a{}" };
  let picker: UmbfySkThemePresetPickerElement;
  let changed: ReturnType<typeof vi.fn>;

  async function pick(values: Record<string, unknown>, from = "saas"): Promise<void> {
    start(values);
    changed = vi.fn();
    picker = await mount(new UmbfySkThemePresetPickerElement(), { value: from, _presets: presets });
    picker.addEventListener("change", changed);
    await press(picker, ".card:nth-child(2)");
  }

  const pressed = () => picker.shadowRoot!.querySelector('[aria-pressed="true"] strong')?.textContent;

  it("lists changed values with what they become, apart from what the previous design left behind", async () => {
    openModal.mockImplementation(async () => {
      expect(theme.getValue().colorPrimary).toBe("#abcdef");
      return { action: "keep" };
    });
    await pick({ ...untouched, colorPrimary: "#abcdef" });

    expect(openModal.mock.calls[0][1]).toBe(UMBFY_REPLACE_VALUES_MODAL);
    expect(asked()).toEqual({
      name: "Studio",
      groups: [
        { title: "Changed since SaaS", fields: [{ alias: "colorPrimary", label: "Primary", value: "#abcdef", next: "#333333" }] },
        {
          title: "Left over from SaaS, not set by Studio",
          fields: [
            { alias: "colorText", label: "Text", value: "#222222", next: "" },
            { alias: "spacingSection", label: "Section padding", value: "spacious", next: "" },
          ],
        },
      ],
    });
  });

  it("Replace takes every value of the design", async () => {
    openModal.mockResolvedValue({ action: "replace" });
    await pick({ ...untouched, colorPrimary: "#abcdef" });
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#333333", colorText: null, spacingSection: null, typeBaseSize: "17", customCss: ".a{}" });
    expect(picker.value).toBe("studio");
    expect(changed).toHaveBeenCalledOnce();
  });

  it("Keep leaves the listed values and takes the rest of the design", async () => {
    openModal.mockResolvedValue({ action: "keep" });
    await pick({ ...untouched, colorPrimary: "#abcdef" });
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#abcdef", colorText: "#222222", spacingSection: ["spacious"], typeBaseSize: "17" });
    expect(picker.value).toBe("studio");
    expect(picker.shadowRoot!.textContent).toContain("were kept");
  });

  it("closing the dialog changes nothing and keeps the previous design selected", async () => {
    openModal.mockRejectedValue(undefined);
    await pick(untouched);
    expect(openModal).toHaveBeenCalledOnce();
    expect(theme.getValue()).toEqual(untouched);
    expect(picker.value).toBe("saas");
    expect(pressed()).toBe("SaaS");
    expect(changed).not.toHaveBeenCalled();

    openModal.mockResolvedValue({ action: "keep" });
    await press(picker, ".card:nth-child(2)");
    expect(picker.value, "the picker can be used again").toBe("studio");
  });

  it("does not ask when it only replaces the previous design's own values", async () => {
    await pick({ colorPrimary: "#111", typeBaseSize: 16, spacingSection: [], customCss: ".a{}" });
    expect(openModal).not.toHaveBeenCalled();
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#333333", typeBaseSize: "17", customCss: ".a{}" });
    expect(picker.value).toBe("studio");
  });

  it("asks about every differing value when the previous design is unknown", async () => {
    openModal.mockResolvedValue({ action: "keep" });
    await pick({ colorPrimary: "#111111", typeBaseSize: 17 }, "");
    expect(asked().groups).toEqual([
      { title: "Set on this theme", fields: [{ alias: "colorPrimary", label: "Primary", value: "#111111", next: "#333333" }] },
    ]);
  });

  it("asks about the palette in use, also for colours no design sets, and drops it on Replace", async () => {
    const palette = { colorPrimary: "#0369a1", colorText: "", colorHeading: "#0B1324", colorLinkHover: "#010101", colorPalette: "ocean" };
    const load = async (action: string) => {
      openModal.mockReset().mockResolvedValue({ action });
      start(palette);
      picker = await mount(new UmbfySkThemePresetPickerElement(), { value: "saas", _presets: presets });
      Reflect.set(picker, "_palettes", palettes);
      await press(picker, ".card:nth-child(2)");
    };
    await load("replace");
    expect(asked().groups).toEqual([
      {
        title: "From the Ocean palette",
        fields: [
          { alias: "colorPrimary", label: "Primary", value: "#0369a1", next: "#333333" },
          { alias: "colorHeading", label: "Heading", value: "#0B1324", next: "" },
        ],
      },
    ]);
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#333333", colorHeading: null, colorLinkHover: "#010101", colorPalette: "" });

    picker.remove();
    await load("keep");
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#0369a1", colorHeading: "#0B1324", colorPalette: "ocean" });
  });

  it("opens one dialog for a double click", async () => {
    openModal.mockReturnValue(new Promise(() => {}));
    await pick(untouched);
    await press(picker, ".card:nth-child(2)");
    expect(openModal).toHaveBeenCalledOnce();
  });
});

describe("the Colours tab", () => {
  const empty = Object.fromEntries(THEME_COLOUR_FIELDS.map(([alias]) => [alias, ""]));
  const ocean = { ...empty, colorPrimary: "#0369a1", colorText: "#0F172A", colorHeading: "#0B1324" };

  async function tab(values: Record<string, unknown>, value = "ocean") {
    start(values);
    return mount(new UmbfySkColourPalettePickerElement(), { value, _palettes: palettes, _presets: presets });
  }

  async function useRose(picker: UmbfySkColourPalettePickerElement) {
    sidebar.mockResolvedValue({ action: "use" });
    await press(picker, '[title="Open Rose"]');
  }

  it("switches palette without asking while the colours are the palette's own", async () => {
    const picker = await tab(ocean);
    await useRose(picker);
    expect(openModal).not.toHaveBeenCalled();
    expect(theme.getValue().colorPrimary).toBe("#BE123C");
    expect(picker.value).toBe("rose");
  });

  it("asks before it replaces a changed colour, and keeps or replaces it", async () => {
    openModal.mockResolvedValue({ action: "keep" });
    const picker = await tab({ ...ocean, colorPrimary: "#abcdef" });
    await useRose(picker);
    expect(asked()).toEqual({
      name: "Rose",
      groups: [{ title: "Changed since Ocean", fields: [{ alias: "colorPrimary", label: "Primary", value: "#abcdef", next: "#BE123C" }] }],
    });
    expect(theme.getValue()).toMatchObject({ colorPrimary: "#abcdef", colorText: "#2A1219" });
    expect(picker.value).toBe("rose");

    openModal.mockResolvedValue({ action: "replace" });
    await useRose(picker);
    expect(theme.getValue().colorPrimary).toBe("#BE123C");
  });

  it("changes nothing when the question is closed", async () => {
    openModal.mockRejectedValue(undefined);
    const values = { ...ocean, colorPrimary: "#abcdef" };
    const picker = await tab(values);
    await useRose(picker);
    expect(theme.getValue()).toEqual(values);
    expect(picker.value).toBe("ocean");
  });

  it("does not take the colours of a palette edited in the sidebar for changed ones", async () => {
    const own = { id: "custom-1", name: "Mine", values: { colorPrimary: "#111111" } };
    const picker = await tab({ ...empty, colorPrimary: "#111111" }, JSON.stringify({ selected: "custom-1", custom: [own] }));
    sidebar.mockResolvedValue({ action: "save-use", name: "Mine", values: { colorPrimary: "#444444" } });
    await press(picker, '[title="Open Mine"]');
    expect(openModal).not.toHaveBeenCalled();
    expect(theme.getValue().colorPrimary).toBe("#444444");
  });

  it("resets one colour, one block or all of them to the palette's own", async () => {
    const values = { ...ocean, colorPrimary: "#abcdef", colorAccent: "#123123", colorHeading: "#999999" };
    const picker = await tab(values);
    expect(picker.shadowRoot!.querySelector(".changes")!.textContent).toContain("Changed since Ocean");

    await press(picker, '[label="Reset Primary"]');
    expect(theme.getValue()).toEqual({ ...values, colorPrimary: "#0369A1" });

    theme.setValue(values);
    await settle();
    await press(picker, '[label="Reset Brand colours"]');
    expect(theme.getValue()).toEqual({ ...values, colorPrimary: "#0369A1", colorAccent: "" });

    theme.setValue(values);
    await settle();
    await press(picker, "#reset-all");
    expect(theme.getValue()).toEqual({ ...ocean, colorPrimary: "#0369A1" });
    expect(picker.shadowRoot!.querySelector(".changes")).toBeNull();
  });

  it("resets to the design when no palette was picked, or a design was picked after it", async () => {
    const picker = await tab({ ...empty, basedOn: "saas", colorPrimary: "#111111", colorText: "#ffffff" }, "ocean");
    await press(picker, '[label="Reset Text"]');
    expect(theme.getValue().colorText).toBe("#222222");
  });

  it("offers no reset on a theme that names neither", async () => {
    const picker = await tab({ ...empty, colorPrimary: "#abcdef" }, "");
    expect(picker.shadowRoot!.querySelector(".changes")).toBeNull();
  });
});

describe("a theme colour field", () => {
  const draft = { ...Object.fromEntries(THEME_COLOUR_FIELDS.map(([a]) => [a, ""])), colorPrimary: "#abcdef", colorPalette: "ocean" };
  const field = (state: Record<string, unknown>) => {
    start(draft);
    return mount(new UmbfySkThemeColorElement(), { value: "#abcdef", _alias: "colorPrimary", _sources: { presets, palettes }, ...state });
  };

  it("goes back to the palette's colour", async () => {
    const element = await field({});
    await press(element, ".reset");
    expect(element.value).toBe("#0369A1");
    expect(element.shadowRoot!.querySelector(".reset")).toBeNull();
  });

  it("offers no reset on another element's colour field", async () => {
    expect((await field({ _alias: "buttonColour" })).shadowRoot!.querySelector(".reset")).toBeNull();
  });
});

describe("the palette sidebar", () => {
  it("resets a changed colour, or its block, to the palette as it was opened", async () => {
    const modal = await mount(new UmbfySkPaletteModalElement(), {
      data: { palette: { id: "custom-1", name: "Mine", values: { colorPrimary: "#111111", colorText: "#222222" } }, builtIn: false, isNew: false, inUse: false },
    });
    const type = async (label: string, value: string) => {
      const input = modal.shadowRoot!.querySelector<HTMLInputElement>(`[label="${label} value"]`)!;
      input.value = value;
      input.dispatchEvent(new Event("change"));
      await modal.updateComplete;
    };
    const values = () => (modal as unknown as { _values: Record<string, string> })._values;
    expect(modal.shadowRoot!.querySelector('[label^="Reset"]')).toBeNull();

    await type("Primary", "#abcdef");
    await type("Accent", "#123123");
    await type("Text", "#999999");
    await press(modal, '[label="Reset Primary"]');
    expect(values()).toEqual({ colorPrimary: "#111111", colorAccent: "#123123", colorText: "#999999" });
    await press(modal, '[label="Reset Brand colours"]');
    expect(values()).toEqual({ colorPrimary: "#111111", colorText: "#999999" });
  });
});

describe("the question", () => {
  it.each([
    ["keep", "keep"],
    ["replace", "replace"],
    ["cancel", undefined],
  ])("%s answers %s", async (button, action) => {
    const context = { setValue: vi.fn(), submit: vi.fn(), reject: vi.fn() };
    const modal = await mount(new UmbfySkReplaceValuesModalElement(), {
      data: { name: "Studio", groups: [{ title: "Changed", fields: [{ alias: "colorText", label: "Text", value: "#222222", next: "" }] }] },
      modalContext: context,
    });
    expect(modal.shadowRoot!.querySelector("li")!.textContent).toBe("Text: #222222 → empty");
    expect(modal.shadowRoot!.querySelector("#replace")!.getAttribute("label")).toBe("Clear values");
    await press(modal, `#${button}`);
    expect(context.submit).toHaveBeenCalledTimes(action ? 1 : 0);
    expect(context.reject).toHaveBeenCalledTimes(action ? 0 : 1);
    if (action) expect(context.setValue).toHaveBeenLastCalledWith({ action });
  });
});
