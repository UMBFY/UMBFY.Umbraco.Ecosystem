import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { UmbfySkThemePresetPickerElement } from "./theme-preset-picker.element.js";
import { UmbfySkDesignSwitchModalElement } from "../modals/design-switch-modal.element.js";
import { UMBFY_DESIGN_SWITCH_MODAL } from "../modals/design-switch-modal.token.js";
import type { ThemeDesignerPreset } from "../api/theme-designer.api.js";

const openModal = vi.hoisted(() => vi.fn());
vi.mock("@umbraco-cms/backoffice/modal", async (original) => ({
  ...(await original<typeof import("@umbraco-cms/backoffice/modal")>()),
  umbOpenModal: openModal,
}));

const presets = [
  { id: "saas", name: "SaaS", values: { colorPrimary: "#111111", spacingSection: ["spacious"], colorText: "#222222" } },
  { id: "studio", name: "Studio", values: { colorPrimary: "#333333", spacingSection: null, colorText: null, spacingGap: null } },
].map((p) => ({ description: "", recipe: {}, ...p })) as unknown as ThemeDesignerPreset[];

const names: Record<string, string> = { spacingSection: "Section padding", colorText: "Body text" };

class HostElement extends UmbLitElement {}
customElements.define("umbfy-test-picker-host", HostElement);

// jsdom has no form validation on element internals, which Umbraco's buttons use.
Object.assign(ElementInternals.prototype, { setValidity: () => {}, setFormValue: () => {}, checkValidity: () => true });

let host: HostElement;
let picker: UmbfySkThemePresetPickerElement;
let theme: Record<string, unknown>;
let changed: ReturnType<typeof vi.fn>;

beforeEach(async () => {
  vi.stubGlobal("SVGAElement", class extends SVGElement {});
  openModal.mockReset();
  theme = { colorPrimary: "#111111", spacingSection: ["spacious"], colorText: "#222222", spacingGap: [], customCss: ".a{}" };
  changed = vi.fn();
  host = new HostElement();
  host.provideContext(UMB_PROPERTY_DATASET_CONTEXT, {
    getHostElement: () => host,
    getProperties: async () => Object.entries(theme).map(([alias, value]) => ({ alias, value })),
    setPropertyValue: (alias: string, value: unknown) => (theme[alias] = value),
  } as never);
  host.provideContext(UMB_CONTENT_WORKSPACE_CONTEXT, {
    getHostElement: () => host,
    IS_CONTENT_WORKSPACE_CONTEXT: true,
    structure: { getPropertyStructureByAlias: async (alias: string) => ({ name: names[alias] }) },
  } as never);
  picker = new UmbfySkThemePresetPickerElement();
  picker.value = "saas";
  (picker as unknown as { _presets: ThemeDesignerPreset[] })._presets = presets;
  picker.addEventListener("change", changed);
  host.attachShadow({ mode: "open" });
  host.shadowRoot!.append(picker);
  document.body.append(host);
  await picker.updateComplete;
});

afterEach(() => {
  host.remove();
  vi.unstubAllGlobals();
});

async function pick(name: string): Promise<void> {
  const card = [...picker.shadowRoot!.querySelectorAll<HTMLButtonElement>(".card")]
    .find((c) => c.querySelector("strong")!.textContent === name)!;
  card.click();
  await new Promise((resolve) => setTimeout(resolve, 20));
  await picker.updateComplete;
}

const pressed = () => picker.shadowRoot!.querySelector('[aria-pressed="true"] strong')?.textContent;

describe("picking a design that leaves filled fields empty", () => {
  it("asks first, naming only the fields that hold a value as the editor sees them", async () => {
    openModal.mockImplementation(async () => {
      expect(theme.colorPrimary).toBe("#111111");
      expect(picker.value).toBe("saas");
      return { action: "clear" };
    });
    await pick("Studio");

    expect(openModal).toHaveBeenCalledOnce();
    expect(openModal.mock.calls[0][1]).toBe(UMBFY_DESIGN_SWITCH_MODAL);
    expect(openModal.mock.calls[0][2].data).toEqual({
      design: "Studio",
      fields: [
        { alias: "spacingSection", label: "Section padding", value: "spacious" },
        { alias: "colorText", label: "Body text", value: "#222222" },
      ],
    });
  });

  it("Clear applies the design and clears those fields", async () => {
    openModal.mockResolvedValue({ action: "clear" });
    await pick("Studio");

    expect(theme).toEqual({ colorPrimary: "#333333", spacingSection: null, colorText: null, spacingGap: null, customCss: ".a{}" });
    expect(picker.value).toBe("studio");
    expect(pressed()).toBe("Studio");
    expect(changed).toHaveBeenCalledOnce();
    expect(picker.shadowRoot!.textContent).toContain("were cleared");
  });

  it("Keep applies the design and leaves those fields as they are", async () => {
    openModal.mockResolvedValue({ action: "keep" });
    await pick("Studio");

    expect(theme).toEqual({ colorPrimary: "#333333", spacingSection: ["spacious"], colorText: "#222222", spacingGap: [], customCss: ".a{}" });
    expect(picker.value).toBe("studio");
    expect(changed).toHaveBeenCalledOnce();
    expect(picker.shadowRoot!.textContent).toContain("were kept");
  });

  it("closing the dialog changes nothing and keeps the previous design selected", async () => {
    const before = structuredClone(theme);
    openModal.mockRejectedValue(undefined);
    await pick("Studio");

    expect(openModal).toHaveBeenCalledOnce();
    expect(theme).toEqual(before);
    expect(picker.value).toBe("saas");
    expect(pressed()).toBe("SaaS");
    expect(changed).not.toHaveBeenCalled();

    openModal.mockResolvedValue({ action: "keep" });
    await pick("Studio");
    expect(picker.value, "the picker can be used again").toBe("studio");
  });

  it("applies without asking when none of those fields holds a value", async () => {
    theme = { colorPrimary: "#111111", spacingSection: [], colorText: "", customCss: ".a{}" };
    await pick("Studio");

    expect(openModal).not.toHaveBeenCalled();
    expect(theme.colorPrimary).toBe("#333333");
    expect(theme.customCss).toBe(".a{}");
    expect(picker.value).toBe("studio");
    expect(changed).toHaveBeenCalledOnce();
  });

  it("opens one dialog for a double click", async () => {
    openModal.mockReturnValue(new Promise(() => {}));
    await pick("Studio");
    await pick("Studio");
    expect(openModal).toHaveBeenCalledOnce();
  });
});

describe("design switch dialog", () => {
  it.each([
    ["keep", "keep"],
    ["clear", "clear"],
    ["cancel", undefined],
  ])("%s answers %s", async (button, action) => {
    const modal = new UmbfySkDesignSwitchModalElement();
    const context = { setValue: vi.fn(), submit: vi.fn(), reject: vi.fn() };
    modal.data = { design: "Studio", fields: [{ alias: "colorText", label: "Body text", value: "#222222" }] };
    modal.modalContext = context as never;
    document.body.append(modal);
    await modal.updateComplete;

    expect(modal.shadowRoot!.textContent).toContain("Body text");
    modal.shadowRoot!.querySelector<HTMLElement>(`#${button}`)!.dispatchEvent(new MouseEvent("click"));
    expect(context.submit).toHaveBeenCalledTimes(action ? 1 : 0);
    expect(context.reject).toHaveBeenCalledTimes(action ? 0 : 1);
    if (action) expect(context.setValue).toHaveBeenLastCalledWith({ action });
    modal.remove();
  });
});
