import { describe, expect, it } from "vitest";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type TokenStyleValue } from "../shared/contracts.js";
import "./color-token-picker.element.js";

describe("umbfy-sk-color-token-picker", () => {
  it("serializes preset token selection via value property", async () => {
    const el = document.createElement("umbfy-sk-color-token-picker") as HTMLElement & {
      value: TokenStyleValue;
    };
    document.body.appendChild(el);
    await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    const next: TokenStyleValue = {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      tokenId: "color.primary",
    };
    el.value = next;
    await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    expect(el.value).toMatchObject({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      tokenId: "color.primary",
    });

    const json = JSON.stringify(el.value);
    expect(JSON.parse(json)).toEqual(el.value);

    document.body.removeChild(el);
  });

  it("dispatches UmbChangeEvent when inherit is clicked", async () => {
    const el = document.createElement("umbfy-sk-color-token-picker") as HTMLElement & {
      value: TokenStyleValue;
      shadowRoot: ShadowRoot | null;
    };
    el.value = {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      tokenId: "color.primary",
    };
    document.body.appendChild(el);
    await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    const events: Event[] = [];
    el.addEventListener(UmbChangeEvent.TYPE, (e) => events.push(e));

    const inheritBtn = el.shadowRoot?.querySelector(
      'button[aria-pressed]',
    ) as HTMLButtonElement | null;
    expect(inheritBtn).toBeTruthy();
    inheritBtn?.click();
    await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    expect(events.length).toBeGreaterThanOrEqual(1);
    expect(el.value.mode).toBe("inherit");

    document.body.removeChild(el);
  });

  it("renders swatches and search for smoke coverage", async () => {
    const el = document.createElement("umbfy-sk-color-token-picker");
    document.body.appendChild(el);
    await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    const root = el.shadowRoot;
    expect(root).toBeTruthy();
    expect(root?.querySelector(".sk-editor")).toBeTruthy();
    expect(root?.querySelectorAll(".sk-swatch").length).toBeGreaterThan(10);
    expect(root?.querySelector('input[type="search"]')).toBeTruthy();
    expect(root?.textContent).toContain("Preview");

    document.body.removeChild(el);
  });
});
